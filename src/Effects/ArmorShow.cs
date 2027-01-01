// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What of a running effect is turned up and down.</summary>
internal enum Drives { Brightness, Count, Size }

/// <summary>
/// Moments of a horse that its armour takes part in: the strides of its gaits, and what else its clips let one hear (<see cref="HorseSteps"/>), a single
/// hoof and a beat of the wings among them. Those from Arrive on only the server knows (<see cref="ArmorMoments"/>), and it tells of landings itself.
/// </summary>
internal enum ArmorMoment { Walk, Trot, Canter, Gallop, Land, Stomp, Kick, Rear, Snort, Fell, Rose, Step, Beat, Arrive, Leave, Mount, Stop, Down, Up }

/// <summary>Swells for <paramref name="Up"/> seconds and sinks for <paramref name="Down"/>, soft at both ends.</summary>
/// <param name="From">What is left at its lowest, 0 to 1.</param>
/// <param name="Gallop">Seconds for one whole breath at a gallop; null: no faster than otherwise.</param>
internal sealed record Breath(double Up, double Down, double From, double? Gallop = null)
{
    internal double At(double seconds)
    {
        var part = seconds < Up ? seconds / Up : 1 - (seconds - Up) / Down;
        return From + (1 - From) * part * part * (3 - 2 * part);
    }
}

/// <param name="Count">How much more it throws than its block says, for <see cref="ArmorShow.BurstSeconds"/>.</param>
internal sealed record Burst(double Count, ArmorMoment[] On);

/// <summary>One effect of one armour (art/armour/*.effects.json, made into <see cref="ArmorRows"/>).</summary>
/// <param name="Place">Where it is, in the axes of the joint.</param>
/// <param name="Turn">And how it is turned there.</param>
internal sealed record ArmorRow(string Armor, string Look, Slot At, Vector3 Place, Quaternion Turn)
{
    /// <summary>Only on the horse with wings, or only on those without; null: on both.</summary>
    internal bool? Wings { get; init; }
    internal Color Color { get; init; } = new(255, 255, 255);
    internal double Size { get; init; } = 1;
    /// <summary>How much there is of it standing, at a walk, at a trot, at a canter and at a gallop; 1 is what its block says.</summary>
    internal double[]? Gaits { get; init; }
    /// <summary>Metres per second at which there is nothing of it, and at which there is all.</summary>
    internal (double From, double Full)? Speed { get; init; }
    internal Breath? Breath { get; init; }
    internal Drives Drives { get; init; }
    internal Burst? Burst { get; init; }
    /// <summary>Only in the air, or only on the ground, and not in water: then no more of it comes, and what is there goes its way; null: anywhere.</summary>
    internal bool? Air { get; init; }
    /// <summary>Its glow is held where the effect is (shaders/held.hlsl), and goes out unless somebody counts for it (<see cref="IShowPlayer.Alive"/>).</summary>
    internal bool Held { get; init; }
}

/// <summary>One effect of one armour that is seen once, at a moment.</summary>
/// <param name="At">The joint it hangs on, with <paramref name="Place"/> and <paramref name="Turn"/> in its axes; null: on the ground, where it stays, in the axes of the body.</param>
/// <param name="Seconds">Until the last of it is gone.</param>
internal sealed record ArmorOnce(string Armor, string Look, ArmorMoment When, Slot? At, Vector3 Place, Quaternion Turn, double Seconds)
{
    internal double Size { get; init; } = 1;
    /// <summary>For a step: from this gait on.</summary>
    internal HorseGait From { get; init; }
}

/// <summary>A sound of one armour at a moment.</summary>
internal sealed record ArmorSound(string Armor, string Cue, ArmorMoment When);

/// <summary>A sound of one armour that is heard in place of <paramref name="Of"/>, one that every horse has.</summary>
internal sealed record ArmorInstead(string Armor, string Cue, string Of);

/// <summary>A sound of one armour that goes on and on: silent at <paramref name="From"/> metres per second, in full at <paramref name="Full"/>.</summary>
internal sealed record ArmorLoop(string Armor, string Cue, double From, double Full);

/// <summary>What a running effect is told: factors on what its block says.</summary>
internal readonly record struct ShowWord(double Brightness, double Count, double Size)
{
    /// <summary>Whether anybody could see the difference. What begins or ends altogether always counts.</summary>
    internal bool Differs(ShowWord other) => Differs(Brightness, other.Brightness) || Differs(Count, other.Count) || Differs(Size, other.Size);
    private static bool Differs(double a, double b) => a != b && (a == 0 || b == 0 || Math.Abs(a - b) > 0.004);
}

/// <summary>What <see cref="ArmorShow"/> needs of the running game. Tests put their own in its place.</summary>
internal interface IShowPlayer
{
    /// <summary>The tick thread.</summary>
    EntityTransform? Where(EntityId horse);
    /// <summary>What it is seen doing; null as long as this screen hasn't drawn it. Any thread.</summary>
    HorseBearing? Bears(EntityId horse);
    /// <summary>How far it is from the one who looks; no end of metres when nobody can say. The tick thread.</summary>
    double Metres(EntityId horse);
    // All below in the round of this screen: there an effect is for this screen alone, as it is on the game's main thread.
    /// <summary>Shows an effect once, on the horse, or where <paramref name="ground"/> says.</summary>
    void Once(EntityId horse, ArmorOnce row, (WorldPosition At, Quaternion Turn)? ground, ShowWord word);
    /// <summary>Begins an effect that runs until it is ended; none, if it can't be played now.</summary>
    VfxHandle Begin(EntityId horse, ArmorRow row, ShowWord word);
    bool Plays(VfxHandle effect);
    void Tell(VfxHandle effect, ShowWord word);
    /// <summary>Somebody still sees to it: 1 to 4 and round again. Begun, it has heard 1.</summary>
    void Alive(VfxHandle effect, int count);
    void End(VfxHandle effect);
}

/// <summary>
/// The light, the embers, the mist and the feathers of the armours, on each player's own game. It goes by what this screen really draws
/// (<see cref="DrawnLooks"/>) and by how fast that moves; the server knows nothing of it. A game that can't draw an armour shows none of this either.
/// </summary>
/// <param name="once">What is seen once, as a horse's clips tell of it.</param>
/// <param name="hum">The sounds that go on and on.</param>
internal sealed class ArmorShow(IShowPlayer player, IReadOnlyList<ArmorRow> rows, Func<EffectsAmount> amount,
    IReadOnlyList<ArmorOnce>? once = null, ArmorHum? hum = null)
{
    /// <summary>What <see cref="EffectsAmount.Reduced"/> leaves, of the number and of the light.</summary>
    internal const double Reduced = 0.5;
    /// <summary>Seconds for which a burst turns an effect up.</summary>
    internal const double BurstSeconds = 0.125;
    /// <summary>Seconds until an effect that couldn't begin, or ended by itself, is tried again.</summary>
    internal const double Again = 2;
    /// <summary>Seconds in which the breath gets as fast as the gallop wants it.</summary>
    private const double Quickens = 0.8;
    /// <summary>So many effects that are seen once are there at one time, of all horses on this screen: ten that gallop leave ninety prints a second.</summary>
    internal const int Most = 96;
    /// <summary>A kick is heard this many seconds before the hooves are out (art/sound/events.py).</summary>
    internal static double After(ArmorMoment moment) => moment switch { ArmorMoment.Beat => BeatAfter, ArmorMoment.Kick => 0.15, _ => 0 };
    /// <summary>Metres from the one who looks beyond which no single hoof is shown.</summary>
    internal const double StepsFar = 45;
    /// <summary>A beat of the wings is heard this many seconds before they press hardest (LEAD in art/sound/events.py), and the next can't come sooner than the other.</summary>
    internal const double BeatAfter = 0.12, BeatAgain = 0.25;
    /// <summary>Seconds over which the speed in the air and the slope of the ground are taken.</summary>
    private const double Calm = 0.15;
    /// <summary>Metres from one step to the next that are no way it went.</summary>
    private const double Jump = 8;
    /// <summary>Seconds from one count to the next for a glow that is held, and without any after which it can't be sure to come back: it is out for good
    /// after 5 (shaders/held.hlsl).</summary>
    internal const double Counts = 0.1, Lost = 4;

    /// <summary>One horse in armour. The tick thread only looks where it is (<see cref="Sight"/>); what comes of that, and all that plays, is the round's of this screen.</summary>
    private sealed class Worn(EntityId horse, string armor, bool wings, Running[] effects, ArmorOnce[] once)
    {
        internal readonly EntityId Horse = horse;
        internal readonly string Armor = armor;
        internal readonly bool Wings = wings;
        internal readonly Running[] Effects = effects;
        internal readonly ArmorOnce[] Once = once;
        /// <summary>Hooves that came down and wings that beat, and when each is to be seen.</summary>
        internal readonly ConcurrentQueue<(ArmorMoment What, HorseGait Gait, WorldPosition? At)> Told = new();
        internal readonly List<(double Due, ArmorOnce Row, (WorldPosition, Quaternion)? Ground)> Waits = [];
        internal double Beat = double.NegativeInfinity;
        /// <summary>What it is seen doing. Nothing of it begins before that is known: it may lie there already.</summary>
        internal HorseBearing Bears;
        internal bool Seen;
        /// <summary>Where it is, and how its way rises: metres up for each along.</summary>
        private (EntityTransform Body, double Rise)? _stand;
        private double _flight;
        internal readonly GaitMeter Pace = new(Mounts.Default.Gaits);
        internal HorseGait Gait;
        internal double Speed;
        /// <summary>From the one who looks.</summary>
        internal double Metres = double.PositiveInfinity;
        /// <summary>Its clip has told that it falls. That is heard before it lies.</summary>
        internal volatile bool Fell;
        internal bool Lies => Fell || Bears == HorseBearing.Lies;
        /// <summary>The moments since the last step, a bit for each.</summary>
        internal int Moments;
        /// <summary>How much of the gallop's haste is in its breath, 0 to 1.</summary>
        internal double Haste;

        /// <summary>One look of the tick thread, in the order in which they were taken.</summary>
        internal void Observe(EntityTransform body, HorseBearing bears, ulong step, double seconds)
        {
            Gait = Pace.Observe(body.Position, step, seconds, body.YawDegrees);
            var rise = _stand?.Rise ?? 0;
            if (_stand?.Body is { } before && seconds > 0 && body.Position.DistanceTo(before.Position) is < Jump and var far)
            {
                var share = 1 - Math.Exp(-seconds / Calm);
                _flight += (far / seconds - _flight) * share;
                var (x, z) = (body.Position.X - before.Position.X, body.Position.Z - before.Position.Z);
                var along = x * Math.Sin(body.YawDegrees * Math.PI / 180) + z * Math.Cos(body.YawDegrees * Math.PI / 180);
                // Along its own way: uphill is uphill backwards too. On the spot it stays as it was.
                if (Math.Abs(along) > 0.3 * seconds) rise += (Math.Clamp((body.Position.Y - before.Position.Y) / along, -1, 1) - rise) * share;
            }
            else (_flight, rise) = (0, 0);
            (_stand, Bears) = ((body, rise), bears);
            // Along the ground the gaits' own measure counts. It takes anything faster than a horse runs for no way at all.
            Speed = bears == HorseBearing.Air ? _flight : Pace.Speed ?? 0;
            Seen = true;
        }

        /// <summary>A place on the ground by the body: right, up and ahead of it, or under a hoof, on the slope it goes on.</summary>
        internal (WorldPosition, Quaternion)? Ground(ArmorOnce row, WorldPosition? hoof)
        {
            if (_stand is not var (body, rise)) return null;
            var (yaw, at) = (body.YawDegrees * Math.PI / 180, body.Position);
            var slope = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)yaw) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)-Math.Atan(rise));
            if (hoof is { } down)
            {
                var ahead = (down.X - at.X) * Math.Sin(yaw) + (down.Z - at.Z) * Math.Cos(yaw);
                at = new(down.X, at.Y + ahead * rise, down.Z);
            }
            var place = Vector3.Transform(row.Place, slope);
            return (new(at.X + place.X, at.Y + place.Y, at.Z + place.Z), slope * row.Turn);
        }
    }

    private sealed class Running(EntityId horse, ArmorRow row)
    {
        private VfxHandle _effect;
        private ShowWord _told;
        private double _tryAt = double.NegativeInfinity, _lookAt, _burstEnds = double.NegativeInfinity, _countedAt;
        private int _count;
        // Each horse begins somewhere else in its breath: a row of them isn't one light that goes on and off.
        private double _breath = row.Breath is { } b ? horse.Value * 0.61803398875 % 1 * (b.Up + b.Down) : 0;

        internal void Step(IShowPlayer player, Worn on, int moments, double much, double now, double passed)
        {
            if (row.Breath is { } breath)
            {
                var whole = breath.Up + breath.Down;
                _breath = (_breath + passed * (1 + on.Haste * (whole / (breath.Gallop ?? whole) - 1))) % whole;
            }
            if (row.Burst is { } burst && burst.On.Any(m => (moments & 1 << (int)m) != 0)) _burstEnds = now + BurstSeconds;
            if (much <= 0 || on.Lies)
            {
                End(player);
                return;
            }
            // This screen stood still for so long that the glow is out for good.
            if (row.Held && !_effect.IsNone && now - _countedAt > Lost) End(player);
            var word = Word(on, much, now);
            if (_effect.IsNone)
            {
                if (now < _tryAt) return;
                (_tryAt, _lookAt, _told, _countedAt, _count) = (now + Again, now + Again, word, now, 1);
                _effect = player.Begin(horse, row, word);
                return;
            }
            if (now >= _lookAt)
            {
                _lookAt = now + Again;
                if (!player.Plays(_effect))
                {
                    _effect = VfxHandle.None;                       // the game took it away
                    return;
                }
            }
            if (row.Held && now - _countedAt >= Counts)
            {
                (_countedAt, _count) = (now, _count % 4 + 1);
                player.Alive(_effect, _count);
            }
            if (!word.Differs(_told)) return;
            _told = word;
            player.Tell(_effect, word);
        }

        private ShowWord Word(Worn on, double much, double now)
        {
            var strong = 1.0;
            if (row.Gaits is { } gaits) strong = gaits[Math.Min((int)(on.Gait is <= HorseGait.Gallop ? on.Gait : HorseGait.Walk), gaits.Length - 1)];
            else if (row.Speed is var (from, full)) strong = Math.Clamp((on.Speed - from) / (full - from), 0, 1);
            else if (row.Breath is { } breath) strong = breath.At(_breath);
            var count = row.Drives == Drives.Count ? strong : 1;
            if (row.Air is { } air && on.Bears != (air ? HorseBearing.Air : HorseBearing.Ground)) count = 0;
            if (now < _burstEnds) count = Math.Max(count, row.Burst!.Count);
            return new(much * (row.Drives == Drives.Brightness ? strong : 1), much * count, row.Size * (row.Drives == Drives.Size ? strong : 1));
        }

        internal void End(IShowPlayer player)
        {
            if (!_effect.IsNone) player.End(_effect);
            (_effect, _tryAt) = (VfxHandle.None, double.NegativeInfinity);
        }
    }

    private readonly ConcurrentDictionary<EntityId, Worn> _worn = new();
    private readonly ConcurrentQueue<Worn> _bare = new();
    private readonly Queue<double> _shown = new();
    /// <summary>What the tick thread saw of one horse in one step.</summary>
    /// <param name="Body">Null: it isn't there any more, or it isn't drawn.</param>
    /// <param name="Metres">From the one who looks.</param>
    private readonly record struct Sight(Worn On, EntityTransform? Body, HorseBearing Bears, double Metres, ulong Step, double Seconds);
    private readonly ConcurrentQueue<Sight> _sights = new();
    /// <summary>So many looks wait at most: a screen that stands still for that long begins anew with the next.</summary>
    private const int MostSights = 4096;
    private ulong _ticks;
    private double _steppedAt = double.NaN;
    private volatile bool _off;

    internal static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The armour this screen draws a horse in, from now on; null: none, or the horse isn't drawn any more. In the round of this screen.</summary>
    internal void Wears(EntityId horse, string? armor, bool wings)
    {
        if (_worn.TryGetValue(horse, out var before) && before.Armor == armor && before.Wings == wings) return;
        if (_worn.TryRemove(horse, out var old)) _bare.Enqueue(old);
        if (armor is null) return;
        Running[] effects = [.. rows.Where(r => r.Armor == armor && (r.Wings ?? wings) == wings).Select(r => new Running(horse, r))];
        ArmorOnce[] moments = [.. once?.Where(r => r.Armor == armor) ?? []];
        if (effects.Length > 0 || moments.Length > 0 || hum?.Knows(armor) == true) _worn[horse] = new Worn(horse, armor, wings, effects, moments);
    }

    /// <summary>Something happened to a horse. Any thread.</summary>
    internal void Happens(EntityId horse, ArmorMoment moment)
    {
        if (!_worn.TryGetValue(horse, out var on)) return;
        if (moment == ArmorMoment.Fell) on.Fell = true;
        else if (moment == ArmorMoment.Rose) on.Fell = false;
        else Interlocked.Or(ref on.Moments, 1 << (int)moment);
    }

    /// <summary>A hoof came down in this gait, there, or its wings beat. Any thread.</summary>
    internal void Moves(EntityId horse, ArmorMoment what, HorseGait gait, WorldPosition? at)
    {
        if (_worn.TryGetValue(horse, out var on) && Array.Exists(on.Once, r => r.When == what)) on.Told.Enqueue((what, gait, at));
    }

    /// <summary>How loud a tone is to be, from 0 to 1: the loudest horse that has it on counts.</summary>
    private double Loudest(ArmorLoop loop)
    {
        var loudest = 0.0;
        foreach (var (_, on) in _worn)
            if (on.Armor == loop.Armor && !on.Lies)
                loudest = Math.Max(loudest, Math.Clamp((on.Speed - loop.From) / (loop.Full - loop.From), 0, 1) * WindLevels.Closeness(on.Metres));
        return loudest;
    }

    /// <summary>The tick thread, every step: where the horses in armour are, which can be asked only there.</summary>
    internal void Tick(double seconds)
    {
        _ticks++;
        if (_off || _worn.IsEmpty) return;
        if (_sights.Count > MostSights) _sights.Clear();
        foreach (var (_, on) in _worn)
        {
            var (metres, bears) = (player.Metres(on.Horse), player.Bears(on.Horse));
            _sights.Enqueue(new(on, bears is null ? null : player.Where(on.Horse), bears ?? default, metres, _ticks, seconds));
        }
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>).</summary>
    internal void Step(double now)
    {
        while (_sights.TryDequeue(out var one))
        {
            one.On.Metres = one.Metres;
            if (one.Body is { } body) one.On.Observe(body, one.Bears, one.Step, one.Seconds);
        }
        if (_off || _worn.IsEmpty && _bare.IsEmpty && hum is not { Silent: false }) return;
        var passed = double.IsNaN(_steppedAt) ? 0 : Math.Clamp(now - _steppedAt, 0, 0.25);
        _steppedAt = now;
        Undress();
        var much = amount() switch { EffectsAmount.Full => 1, EffectsAmount.Reduced => Reduced, _ => 0 };
        foreach (var (_, on) in _worn)
        {
            // What it does is known on any thread: one that has just put its armour on doesn't wait for the tick thread's next look.
            if (!on.Seen && player.Bears(on.Horse) is { } bears) (on.Bears, on.Seen) = (bears, true);
            if (!on.Seen) continue;
            on.Haste += ((on.Gait == HorseGait.Gallop ? 1 : 0) - on.Haste) * (1 - Math.Exp(-passed / Quickens));
            var moments = Interlocked.Exchange(ref on.Moments, 0);
            foreach (var effect in on.Effects) effect.Step(player, on, moments, much, now, passed);
            if (on.Once.Length > 0) Once(on, moments, much, now);
        }
        hum?.Step(passed, now, Loudest);
    }

    private void Once(Worn on, int moments, double much, double now)
    {
        foreach (var row in on.Once)
            if ((moments & 1 << (int)row.When) != 0) on.Waits.Add((now + After(row.When), row, row.At is null ? on.Ground(row, null) : null));
        while (on.Told.TryDequeue(out var one))
        {
            if (one.What == ArmorMoment.Beat && now - on.Beat < BeatAgain || one.What == ArmorMoment.Step && (on.Bears != HorseBearing.Ground || on.Metres > StepsFar)) continue;
            if (one.What == ArmorMoment.Beat) on.Beat = now;
            foreach (var row in on.Once)
                if (row.When == one.What && one.Gait >= row.From)
                    on.Waits.Add((now + After(one.What), row, row.At is null ? on.Ground(row, one.At) : null));
        }
        while (_shown.TryPeek(out var over) && over <= now) _shown.Dequeue();
        for (var i = 0; i < on.Waits.Count;)
        {
            var (due, row, ground) = on.Waits[i];
            if (due > now)
            {
                i++;
                continue;
            }
            on.Waits.RemoveAt(i);
            // On the ground, and nobody has seen it anywhere yet; or there is too much of it.
            if (much <= 0 || on.Lies || row.At is null && ground is null || _shown.Count >= Most) continue;
            _shown.Enqueue(now + row.Seconds);
            player.Once(on.Horse, row, ground, new(much, much, row.Size));
        }
    }

    private void Undress()
    {
        while (_bare.TryDequeue(out var bare))
            foreach (var effect in bare.Effects) effect.End(player);
    }

    /// <summary>The mod goes. For whoever owns what the round does (<see cref="ScreenRound.Leaves"/>).</summary>
    internal void End()
    {
        _off = true;
        _sights.Clear();
        Undress();
        foreach (var (_, on) in _worn)
            foreach (var effect in on.Effects) effect.End(player);
        _worn.Clear();
        hum?.End();
    }
}

/// <summary>Plays them through Kiln.Vfx, on this screen alone.</summary>
/// <param name="bears">What a horse is seen doing. Any thread.</param>
/// <param name="here">Where the player stands.</param>
internal sealed class LiveShow(Logger log, Func<EntityId, HorseBearing?> bears, PlayerPlace here) : IShowPlayer
{
    private readonly HashSet<string> _said = [];

    public HorseBearing? Bears(EntityId horse) => bears(horse);

    public double Metres(EntityId horse)
    {
        try { return here.At is { } own && World.Position(horse) is { } there ? own.DistanceTo(there) : double.PositiveInfinity; }
        catch (KilnUnavailableException) { return double.PositiveInfinity; }
    }

    public void Once(EntityId horse, ArmorOnce row, (WorldPosition At, Quaternion Turn)? ground, ShowWord word)
    {
        try
        {
            if (Vfx.Available) Play(horse, row, ground, word);
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (_said.Add(row.Look)) log.Info($"The armor's effect '{row.Look}' is not played: {e.Message}");
        }
    }

    /// <summary>On this screen, or, from the server's tick, on everybody's near by.</summary>
    internal static void Play(EntityId horse, ArmorOnce row, (WorldPosition At, Quaternion Turn)? ground, ShowWord word)
    {
        var much = new VfxParams().Set("brightness", (float)word.Brightness).Set("count", (float)word.Count).Set("size", (float)word.Size);
        var (look, lasts) = (HorseLooks.Id(row.Look), TimeSpan.FromSeconds(row.Seconds));
        if (row.At is { } slot) _ = Vfx.PlayOn(look, horse, slot, new Offset(row.Place, default, row.Turn), much, lasts);
        else if (ground is { } there) _ = Vfx.PlayAt(look, there.At, there.Turn, parameters: much, lifetime: lasts);
    }

    public EntityTransform? Where(EntityId horse)
    {
        try { return World.Transform(horse); }
        catch (KilnUnavailableException) { return null; }
    }

    public VfxHandle Begin(EntityId horse, ArmorRow row, ShowWord word)
    {
        try
        {
            if (!Vfx.Available) return VfxHandle.None;
            var first = new VfxParams().Set("color", row.Color).Set("brightness", (float)word.Brightness).Set("count", (float)word.Count).Set("size", (float)word.Size);
            if (row.Held) first.Set(Counted, 1f);
            return Vfx.PlayOn(HorseLooks.Id(row.Look), horse, row.At, new Offset(row.Place, default, row.Turn), first, Vfx.UntilStopped);
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (_said.Add(row.Look)) log.Info($"The armor's effect '{row.Look}' is not played: {e.Message}");
            return VfxHandle.None;
        }
    }

    public bool Plays(VfxHandle effect) => Vfx.IsPlaying(effect);

    public void Tell(VfxHandle effect, ShowWord word)
    {
        Vfx.Set(effect, "brightness", (float)word.Brightness);
        Vfx.Set(effect, "count", (float)word.Count);
        Vfx.Set(effect, "size", (float)word.Size);
    }

    /// <summary>What shaders/held.hlsl reads as numbers0.x.</summary>
    private const string Counted = "number0";

    public void Alive(VfxHandle effect, int count) => Vfx.Set(effect, Counted, (float)count);

    public void End(VfxHandle effect) => Vfx.Stop(effect);
}
