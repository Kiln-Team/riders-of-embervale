// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="OwnRipples"/> knows of her at one picture.</summary>
/// <param name="AheadX">The way she goes, or looks while she goes nowhere, over the ground; as long as 1.</param>
/// <param name="Speed">Metres a second over the water, however fast she falls or climbs with it.</param>
/// <param name="Water">How high the water under her lies; null: there is none, or nobody can tell.</param>
/// <param name="Size">1: as big as she is made for the game.</param>
internal readonly record struct OverWater(double X, double Y, double Z, double AheadX, double AheadZ, double Speed, double? Water, double Size);

/// <summary>
/// What a dragon who flies low does to the surface of the game's own water: a furrow under her and a wake of two crests that run apart behind her; under her strokes a hollow with rings that run out of it, as she hovers; one
/// great ring as she pulls up out of a dive; and all over it the small rings of the spray that comes down again (the spray itself is <see cref="OwnWash"/>'s). It is made of cones (<see cref="IPresses"/>): two that
/// lie in each other and cancel leave a ring, and a crest that has to move is let down where it was as it is lifted further out. Nothing of the game.
/// </summary>
/// <param name="strong">The one number for all of it, how deep and high the water goes: 1 is as it was made.</param>
internal sealed class OwnRipples(IPresses player, double strong)
{
    /// <summary>Metres over the water from where on it feels her, and where all of it does; from which speed there is a wake; and up to which her strokes press a hollow.</summary>
    internal static readonly (double From, double Full) Lows = (24, 9), Fast = (9, 20), Slow = (17, 6);
    /// <summary>In quarters of a metre: the furrow under her and the crests beside it.</summary>
    internal const double Furrow = 1.8, Crest = 1.3;
    /// <summary>The first crest is lifted so many metres to each side of her, and again so much further out for every so many metres behind her, so often: 24 degrees to each side.</summary>
    internal const double Aside = 6.2, Out = 2.1, Back = 4.6;
    internal const int Steps = 5;
    private const double FurrowWide = 4.6, CrestWide = 3.3;
    /// <summary>The hollow of a stroke, and its ring; and what a stroke does at full speed: she is gone before it is there.</summary>
    internal const double Hollow = 1.05, Ring = 2.2, RingFast = 1.1, RingPullsUp = 3;
    private const double HollowWide = 9, HollowLasts = 0.35, HollowFades = 0.2;
    /// <summary>A ring: from and to how many metres from the middle, as fast as that, in one step every so many seconds; each lasts and fades so long.</summary>
    private const double RingFrom = 8.5, RingTo = 21.5, RingPullsUpTo = 26, RingRuns = 8, RingWide = 3.4, RingEvery = 0.2, RingLasts = 0.26, RingFades = 0.12;
    /// <summary>The drops: one press for each size, that is somewhere else every so many seconds.</summary>
    private static readonly (double Wide, double Deep)[] s_drops = [(0.6, 0.95), (0.9, 0.88), (1.2, 0.8), (1.5, 0.72)];
    internal const double DropStays = 0.15;
    /// <summary>The metres of her way that are kept, and how far apart; and what between two pictures is no flight.</summary>
    private const double WayKept = 60, WayEvery = 0.5, Jump = 20;
    /// <summary>No more than so many of one dragon at once; and no more laid anew in one step: while she gets faster all of them want to be, and each is there twice for a moment.</summary>
    internal const int Most = 44, Anew = 4;
    /// <summary>Seconds after which a ring that couldn't come doesn't any more.</summary>
    private const double TooLate = 0.3;

    private enum What { Furrow, Lifts, Lowers, Drops }
    private sealed class Held(What what, double aside, double ahead, double wide, double deep)
    {
        internal What What => what;
        internal double Aside => aside;
        internal double Ahead => ahead;
        internal double Wide => wide;
        internal double Deep => deep;
        internal readonly HeldPress Press = new();
        internal double JumpsAt;
        internal (double X, double Z) Spot;
    }
    /// <summary>One that comes once and stays where it is.</summary>
    /// <param name="Inner">As wide as this there is a second one in it that takes its middle away again: a ring. 0: none.</param>
    private readonly record struct Still(double At, WorldPosition Place, double Wide, double Inner, double Deep, double Lasts, double Fades);

    private readonly Lock _lock = new();
    private readonly List<Held> _held = Plan();
    private readonly List<Still> _comes = [];
    private readonly StillPresses _still = new(player);
    /// <summary>Where she was, the newest last, and how far she had come.</summary>
    private readonly List<(double X, double Z, double AheadX, double AheadZ, double Come)> _way = [];
    private readonly Random _random = new(7);
    private OverWater _her;
    private PictureRate _rate = new();
    private double _share;
    /// <summary>The next one to be laid anew: each has its turn.</summary>
    private int _turn;
    /// <summary>She was somewhere else, or nothing was drawn for a while: what presses for her now would do it in the wrong place.</summary>
    private bool _broken;
    /// <summary>There was room for a whole wake as she began it.</summary>
    private bool _wakes;
    private bool _loaded, _over;
    private volatile int _many;

    /// <summary>How many of them press now. Any thread.</summary>
    internal int Presses => _many;
    internal bool Runs => Presses > 0;

    private int Count()
    {
        var many = _still.Many;
        foreach (var one in _held) many += one.Press.Many;
        return many;
    }

    private static List<Held> Plan()
    {
        List<Held> all = [new(What.Furrow, 0, 2, FurrowWide, Furrow)];
        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
            for (var i = 0; i <= Steps; i++)
            {
                double High(int step) => Crest * Math.Pow(1 - step / (double)Steps, 0.8);
                if (i > 0) all.Add(new(What.Lowers, side * (Aside + (i - 1) * Out), 1 - i * Back, CrestWide, High(i - 1)));
                if (i < Steps) all.Add(new(What.Lifts, side * (Aside + i * Out), 1 - i * Back, CrestWide, -High(i)));
            }
        foreach (var (wide, deep) in s_drops) all.Add(new(What.Drops, 0, 0, wide, deep));
        return all;
    }

    /// <summary>The game's own threads, at every picture: where she is drawn. All that goes with her goes along.</summary>
    /// <param name="stroke">Her wings are at their hardest: how hard, 0 to 1; otherwise 0. <paramref name="opens"/>: they slam open out of a dive.</param>
    /// <returns>False: this picture was left out (<see cref="Briefly"/>), and has to be told of a stroke again.</returns>
    internal bool Drawn(in OverWater her, double now, double stroke, double opens)
    {
        if (!Briefly.Enter(_lock)) return false;
        try
        {
            var passed = _rate.Next(now);
            if (!Goes(her, passed))
            {
                _comes.Clear();
                _broken = true;
            }
            _her = her;
            if (_broken || _share <= 0 || Near(her) is not (> 0 and var near)) return true;
            if (stroke > 0) Strokes(her, now, stroke * near);
            if (opens > 0 && her.Water is { } y) Rings(new(her.X, y, her.Z), now, RingPullsUp * opens * near, RingPullsUpTo * her.Size, her.Size);
            foreach (var one in _held)
                if (one.Press.Many > 0) one.Press.Moves(player, PlaceOf(one, now));
            _many = Count();
            return true;
        }
        finally { _lock.Exit(); }
    }

    /// <returns>False: she was somewhere else, and it is not one way.</returns>
    private bool Goes(in OverWater her, double passed)
    {
        if (_way.Count > 0)
        {
            var (x, z, _, _, come) = _way[^1];
            var step = Math.Sqrt((her.X - x) * (her.X - x) + (her.Z - z) * (her.Z - z));
            if (passed is >= 0 and < PictureRate.Breaks && step <= Jump)
            {
                if (step < WayEvery) return true;
                _way.Add((her.X, her.Z, her.AheadX, her.AheadZ, come + step));
                if (_way[0].Come < come - WayKept) _way.RemoveRange(0, _way.Count / 4);
                return true;
            }
            _way.Clear();
        }
        _way.Add((her.X, her.Z, her.AheadX, her.AheadZ, 0));
        return false;
    }

    /// <summary>How near she is to it, 0 to 1.</summary>
    internal static double Near(in OverWater her) => her.Water is not { } y || her.Y < y - 3 * her.Size ? 0 : AirBurst.Smooth((her.Y - y) / her.Size, Lows.From, Lows.Full);

    private void Strokes(in OverWater her, double now, double hard)
    {
        if (her.Water is not { } y) return;
        var slow = AirBurst.Smooth(her.Speed, Slow.From, Slow.Full);
        WorldPosition under = new(her.X, y, her.Z);
        if (slow > 0) Comes(new(now, under, HollowWide * her.Size, 0, Hollow * hard * slow, HollowLasts, HollowFades));
        Rings(under, now + RingEvery, (RingFast + (Ring - RingFast) * slow) * hard, RingTo * her.Size, her.Size);
    }

    /// <summary>A ring that runs out: at each step two cones in each other, and the same again the other way round as the next one comes.</summary>
    private void Rings(WorldPosition middle, double now, double high, double to, double size)
    {
        var (from, runs, wide) = (RingFrom * size, RingRuns * size, RingWide * size);
        var steps = (int)((to - from) / (runs * RingEvery));
        for (var i = 0; i < steps; i++)
        {
            var radius = from + i * runs * RingEvery;
            var deep = high * Math.Pow(1 - i / (double)steps, 0.6) * radius / wide;
            Comes(new(now + i * RingEvery, middle, radius, radius - wide, -deep, RingLasts, RingFades));
            Comes(new(now + (i + 1) * RingEvery, middle, radius, radius - wide, deep, RingLasts, RingFades));
        }
    }

    private void Comes(in Still one)
    {
        if (_comes.Count < 128) _comes.Add(one);
    }

    private WorldPosition PlaceOf(Held one, double now)
    {
        var (size, y) = (_her.Size, _her.Water ?? _her.Y);
        if (one.What == What.Drops)
        {
            if (now >= one.JumpsAt)
            {
                one.JumpsAt = now + DropStays;
                var fast = AirBurst.Smooth(_her.Speed, Fast.From, Fast.Full);
                if (_random.NextDouble() < fast) one.Spot = Behind((_random.NextDouble() < 0.5 ? -1 : 1) * (5 + 9 * _random.NextDouble()) * size, (-3 - 23 * _random.NextDouble()) * size);
                else
                {
                    var (angle, far) = (_random.NextDouble() * Math.Tau, (8 + 9 * _random.NextDouble()) * size);
                    one.Spot = (_her.X + Math.Sin(angle) * far, _her.Z + Math.Cos(angle) * far);
                }
            }
            return new(one.Spot.X, y, one.Spot.Z);
        }
        var (x, z) = Behind(one.Aside * size, one.Ahead * size);
        return new(x, y, z);
    }

    /// <summary>A place beside the way she has come: in a curve the wake lies in the curve.</summary>
    private (double X, double Z) Behind(double aside, double ahead)
    {
        var (x, z, aheadX, aheadZ) = (_her.X, _her.Z, _her.AheadX, _her.AheadZ);
        if (ahead < 0 && _way.Count > 1)
        {
            var (last, left) = (_way[^1], -ahead);
            var over = Math.Sqrt((x - last.X) * (x - last.X) + (z - last.Z) * (z - last.Z));
            for (var i = _way.Count - 1; i >= 0; i--)
            {
                var come = last.Come + over - _way[i].Come;
                if (come < left && i > 0) continue;
                (x, z, aheadX, aheadZ) = (_way[i].X, _way[i].Z, _way[i].AheadX, _way[i].AheadZ);
                ahead = come - left;
                break;
            }
        }
        return (x + aheadX * ahead + aheadZ * aside, z + aheadZ * ahead - aheadX * aside);
    }

    /// <summary>In the round of this screen: what has to begin begins, and what is over ends.</summary>
    /// <param name="share">How much of it this screen may have, 0 to 1; 0 while she isn't drawn.</param>
    internal void Step(double now, double share)
    {
        lock (_lock)
        {
            if (_over) return;
            if (!_loaded) player.Loads();
            _loaded = true;
            _share = share * strong;
            Works(now);
            _many = Count();
        }
    }

    private void Works(double now)
    {
        var near = _share > 0 ? Near(_her) : 0;
        if (!(near > 0) || _broken)
        {
            _broken = false;
            Ends();
            return;
        }
        _still.Step(now);
        for (var i = 0; i < _comes.Count; i++)
        {
            var one = _comes[i];
            if (now < one.At) continue;
            _comes.RemoveAt(i--);
            // What wasn't lifted isn't let down again: that would be a hole.
            if (!Lays(one, now) && one is { Inner: > 0, Deep: < 0 } && _comes.FindIndex(o => o.Deep == -one.Deep && o.Wide == one.Wide && o.Place == one.Place) is >= 0 and var other) _comes.RemoveAt(other);
        }
        if (_rate.Stands(now, _her.Speed)) EndsHeld();
        else Holds(now, near);
    }

    private bool Lays(in Still one, double now)
    {
        var strength = WaterPress.Once(one.Deep * _share, one.Lasts, one.Fades, _rate.Pictures);
        // A ring that is lifted leaves room for what lets it down.
        var needs = one.Inner <= 0 ? 1 : one.Deep < 0 ? 4 : 2;
        if (Math.Abs(strength) < WaterPress.Least || Count() + needs > Most || player.Free < needs || one.Deep < 0 && now - one.At > TooLate) return false;
        // A ring without its inner half would be a hole.
        return _still.Lays(one.Place, one.Wide, strength, one.Fades, now + one.Lasts, one.Inner, -strength);
    }

    private void Holds(double now, double near)
    {
        var (many, anew, first, pictures, fast) = (Count(), 0, _turn, _rate.Pictures, AirBurst.Smooth(_her.Speed, Fast.From, Fast.Full));
        // All of a wake or nothing of it: where many dragons fly over one lake there isn't room for each of them.
        _wakes = fast > 0 && (_wakes || Math.Min(player.Free, Most - many) >= _held.Count - s_drops.Length);
        for (var i = 0; i < _held.Count; i++)
        {
            var at = (first + i) % _held.Count;
            var (one, press) = (_held[at], _held[at].Press);
            var (deep, wide, drops) = (one.Deep * near * _share, one.Wide * _her.Size, one.What == What.Drops);
            if (!drops) wide = WaterPress.Joins(wide, _her.Speed, pictures);
            var wants = drops ? WaterPress.Jumps(deep, DropStays, pictures) : _wakes ? WaterPress.Drawn(deep * fast, wide, _her.Speed, pictures) : 0;
            var before = press.Many;
            var again = press.Keeps(player, now, wants, wide, RingFades, wants == 0 ? default : PlaceOf(one, now), many < Most, anew < Anew);
            many += press.Many - before;
            if (again && ++anew <= Anew) _turn = (at + 1) % _held.Count;
        }
    }

    /// <summary>She is gone, and so is all of this: nothing begins any more.</summary>
    internal void End()
    {
        lock (_lock)
        {
            _over = true;
            Ends();
            _many = Count();
        }
    }

    /// <summary>She is over land, high up or on the ground. What is in the water runs out by itself.</summary>
    private void Ends()
    {
        _comes.Clear();
        _still.Ends();
        EndsHeld();
    }

    private void EndsHeld()
    {
        _wakes = false;
        foreach (var one in _held) one.Press.Ends(player);
    }
}
