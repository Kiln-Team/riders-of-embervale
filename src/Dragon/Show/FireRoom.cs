// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Pieces of one kind in one of our effects: so many a second, or so many at once, and how long one of them lives. <paramref name="For"/>: seconds after which no more come (0: until it is ended).</summary>
internal readonly record struct FirePart(double Rate, int Burst, double Least, double Longest, double For = 0)
{
    /// <summary>The share of them that is still there at this age: they live for anything between the two.</summary>
    internal double Lives(double age) => age < Least ? 1 : age >= Longest ? 0 : (Longest - age) / (Longest - Least);

    /// <summary>Seconds one has lived on average by this age.</summary>
    internal double Lived(double age) =>
        age <= Least ? Math.Max(0, age) : age >= Longest ? (Least + Longest) / 2 : age - (age - Least) * (age - Least) / (2 * (Longest - Least));
}

/// <summary>What <see cref="FireRoom"/> needs of a screen beyond what fire is drawn with.</summary>
internal interface IFireScreen : IBreathScreen
{
    /// <summary>From now on so much less of it comes (0: nothing more). What is there stays and burns out.</summary>
    void Thins(VfxHandle look, float share);
    /// <summary>As <see cref="IBreathScreen.Once"/>, so much of it.</summary>
    void Once(string look, WorldPosition at, Quaternion turn, float size, float share);
    /// <summary>All there is of it can be seen through: 1 not at all, 0 it isn't seen any more.</summary>
    void Fades(VfxHandle look, float left);
}

/// <summary>
/// Stands between the fire of all dragons and one player's screen and counts its pieces. When there are too many, what fire has left on the ground goes first: that of the fire farthest from the
/// viewer, and of that the oldest. Then strikes farther away get thinner, and the sign of one that draws breath while others burn. The jet and the strike nearest to the viewer are never touched.
/// </summary>
/// <remarks>
/// What lies on the ground is laid in stretches of a few seconds, so that the oldest can go. Kiln forgets an effect that was stopped, and then it can't be faded any more: a stretch that is done is therefore
/// told to let nothing more come, and is stopped when it has burnt out.
/// </remarks>
internal sealed class FireRoom(IFireScreen screen) : IBreathScreen
{
    /// <summary>
    /// Pieces of our dragon fire on one screen at the same time. This is our own number and no limit of Kiln or of the game. The reason is the frame rate: hundreds of large pieces one sees through, one
    /// over the other, take the graphics card's time. How much is not measured yet: read the time of a picture in the game before and while a dragon burns a wall (out/dragon/FIGHT.md, FX), and turn it here.
    /// The jet itself is the game's own effect and is not in it.
    /// </summary>
    internal const int Most = 1000;
    /// <summary>Seconds in which what has to go fades away, and seconds that one stretch on the ground is laid. A stretch goes on for a moment while the next begins, or there would be a gap.</summary>
    internal const double FadesFor = 0.5, StretchFor = 2, Overlaps = 0.08;
    /// <summary>Pieces kept free for a blast or a wall that gives way, and for what comes between two looks at it.</summary>
    internal const double Spare = 120, Margin = 25;
    /// <summary>And for the first blow of one that draws breath.</summary>
    internal const double Blow = 100;
    /// <summary>No strike gets thinner than that, and nothing is laid on the ground that would be thinner than that.</summary>
    internal const float Least = 0.15f, LeastLaid = 0.25f;
    /// <summary>A sign warns whoever stands before her: it is never thinner than that.</summary>
    internal const float LeastSign = 0.5f;
    /// <summary>The burning patches a wild one's sweep leaves (dragon-flames, six of them). They come one by one as the server says (<see cref="WildStrips"/>), so room is kept for all of them.</summary>
    internal const double Patches = 6 * 28;
    /// <summary>Metres: what a strike leaves lies so near to it. And from farther to farther away what lies on the ground goes in steps as long as this.</summary>
    private const double Beside = 12, Step = 25;

    /// <summary>As in blocks/dragon.vfx.json; a test compares them.</summary>
    internal static readonly IReadOnlyDictionary<string, FirePart[]> Parts = new Dictionary<string, FirePart[]>
    {
        [DragonKinds.Draws] = [new(280, 0, 0.9, 1.3), new(60, 0, 0.9, 1.3), new(60, 0, 0.9, 1.3)],
        [DragonKinds.Maw] = [new(0, 1, 40, 40), new(0, 1, 40, 40), new(30, 0, 0.3, 0.55)],
        [DragonKinds.Bursts] = [new(0, 16, 0.28, 0.55), new(0, 60, 0.5, 1.2)],
        [DragonKinds.Coughs] = [new(1, 1, 1.4, 2.4, 1.1), new(26, 0, 0.5, 1.1, 0.8)],
        [DragonKinds.Strike] =
        [
            new(42, 0, 0.7, 1.3), new(34, 0, 0.5, 0.95), new(8, 0, 1.2, 2.1), new(24, 0, 1, 1.9), new(40, 0, 0.7, 1.6), new(32, 0, 1, 2.1),
        ],
        [DragonKinds.Steam] = [new(8, 0, 1.4, 2.6), new(60, 0, 0.6, 1.2)],
        [DragonKinds.Trail] = [new(11, 0, 3.5, 4.4), new(24, 0, 3.5, 4.4), new(2.5, 0, 8.5, 9.4), new(10, 0, 1.4, 2.6)],
        [DragonKinds.Trench] = [new(8, 0, 4.6, 6.8), new(8, 0, 4.7, 5.9), new(14, 0, 4.7, 5.9), new(1, 0, 3, 4.6)],
        [DragonKinds.Scar] = [new(6, 0, 3.7, 4.6), new(5, 0, 7, 9)],
        [DragonKinds.Blast] = [new(0, 20, 0.45, 0.85), new(0, 12, 0.6, 1.1), new(0, 9, 1.4, 2.4), new(0, 26, 1, 1.9)],
        [DragonKinds.Breaks] = [new(0, 22, 0.9, 1.8), new(0, 7, 1.3, 2.3), new(0, 16, 1, 1.9), new(0, 12, 1.1, 2.1)],
        [DragonKinds.Fells] = [new(0, 12, 0.8, 1.6), new(0, 5, 1, 1.9), new(0, 26, 1.1, 2.3), new(0, 10, 0.9, 1.9)],
        [DragonKinds.Torch] = [new(0, 13, 1.1, 2), new(0, 6, 0.9, 1.7), new(0, 14, 0.8, 1.8)],
    };

    /// <summary>So many there are of it once it has run for a while.</summary>
    internal static double Steady(string look) => Parts[look].Sum(static p => p.Rate * p.Lived(double.MaxValue));

    private sealed class Run(string look, VfxHandle handle, VfxHandle asked, WorldPosition at, double born, float share = 1)
    {
        internal readonly string Look = look;
        /// <summary>The effect itself, and by which one <see cref="DragonBreaths"/> knows it: that of the first stretch.</summary>
        internal readonly VfxHandle Handle = handle, Asked = asked;
        internal WorldPosition At = at;
        internal readonly double Born = born;
        internal double Until = double.PositiveInfinity, FadesSince = double.PositiveInfinity;
        /// <summary>Nothing more comes of it.</summary>
        internal bool Shut;
        /// <summary>From when on it has come how thick.</summary>
        internal readonly List<(double From, float Share)> Shares = [(born, share)];
        internal float Share => Shares[^1].Share;
        internal bool Runs => double.IsPositiveInfinity(Until);
        internal bool Fades => !double.IsPositiveInfinity(FadesSince);
        internal bool Lies => Look is DragonKinds.Trail or DragonKinds.Trench or DragonKinds.Scar;
        internal bool Strikes => Look is DragonKinds.Strike or DragonKinds.Steam;
        internal double Longest => Parts[Look].Max(static p => p.Longest);
        /// <summary>When the last of it is gone, if it is to end at all.</summary>
        internal double Gone => (Handle.IsNone ? Born : Until) + Longest;

        internal double Alive(double then)
        {
            if (then >= FadesSince + FadesFor) return 0;
            var alive = 0.0;
            foreach (var part in Parts[Look])
            {
                if (part.Burst > 0) alive += part.Burst * Shares[0].Share * part.Lives(then - Born);
                if (part.Rate <= 0) continue;
                var ends = Math.Min(Math.Min(then, Until), part.For > 0 ? Born + part.For : double.PositiveInfinity);
                for (var i = 0; i < Shares.Count; i++)
                {
                    var to = i + 1 < Shares.Count ? Math.Min(ends, Shares[i + 1].From) : ends;
                    if (to > Shares[i].From) alive += part.Rate * Shares[i].Share * (part.Lived(then - Shares[i].From) - part.Lived(then - to));
                }
            }
            return alive;
        }
    }

    /// <summary>What <see cref="DragonBreaths"/> takes for one effect on the ground: one stretch after the other.</summary>
    private sealed class Strip(string look, float size, Run last)
    {
        internal readonly string Look = look;
        internal readonly float Size = size;
        internal Run Last = last;
    }

    private readonly List<Run> _runs = [];
    private readonly Dictionary<VfxHandle, Strip> _strips = [];
    private double _now, _patchesUntil = double.NegativeInfinity;
    private WorldPosition? _here;

    /// <summary>Something still burns out that has to be looked after.</summary>
    internal bool Any => _runs.Count > 0;

    /// <summary>All of it at this time, if everything goes on as it does.</summary>
    internal double Pieces(double then)
    {
        var all = then < _patchesUntil ? Patches : 0;
        foreach (var run in _runs) all += run.Alive(then);
        return all;
    }

    /// <summary>Before anything is drawn in a step. <paramref name="here"/>: where the viewer is; null: as last.</summary>
    /// <param name="wildBurns">A wild one's fire is on the ground: its patches burn as long as they hurt.</param>
    internal void Begins(double now, WorldPosition? here, bool wildBurns)
    {
        (_now, _here) = (now, here ?? _here);
        if (wildBurns) _patchesUntil = now + DragonNumbers.StripBurns + 0.8;
        for (var i = _runs.Count - 1; i >= 0; i--)
        {
            var run = _runs[i];
            if (run.Lies && !run.Shut && now >= run.Until) Shuts(run);
            if (now < run.Gone) continue;
            if (run.Lies) screen.End(run.Handle, true);
            _runs.RemoveAt(i);
        }
    }

    /// <summary>After everything is drawn in a step.</summary>
    internal void Fits()
    {
        Thins();
        while (Pieces(_now + FadesFor) > Most - Margin - Announced() && Worst() is { } worst) Goes(worst);
        for (var i = _runs.Count - 1; i >= 0; i--)
        {
            var run = _runs[i];
            if (!run.Fades) continue;
            if (_now < run.FadesSince + FadesFor)
            {
                screen.Fades(run.Handle, (float)Math.Clamp(1 - (_now - run.FadesSince) / FadesFor, 0, 1));
                continue;
            }
            screen.End(run.Handle, true);
            _runs.RemoveAt(i);
        }
    }

    /// <summary>The strike nearest to the viewer is whole. The others, and signs, share what would be left if nothing lay on the ground.</summary>
    private void Thins()
    {
        var strikes = Strikes();
        if (strikes.Count == 0) return;
        Comes(strikes[0], 1);
        List<Run> others = [.. strikes.Skip(1), .. Signs()];
        if (others.Count == 0) return;
        var share = (Most - Kept() - Mouths() - Steady(strikes[0].Look)) / others.Sum(static r => Steady(r.Look));
        foreach (var one in others) Comes(one, (float)Math.Clamp(share, one.Strikes ? Least : LeastSign, 1));
    }

    private IEnumerable<Run> Signs() => _runs.Where(static r => r.Look == DragonKinds.Draws && r.Runs);

    private double Kept() => Spare + Announced();

    /// <summary>One that draws breath will strike in a moment, all at once.</summary>
    private double Announced() => Signs().Any() ? Blow : 0;

    /// <summary>Those that burn, the nearest first.</summary>
    private List<Run> Strikes() => [.. _runs.Where(static r => r.Strikes && r.Runs).OrderBy(Away)];

    /// <summary>The glow in their mouths, and the wild one's patches: nobody touches that.</summary>
    private double Mouths() => _runs.Where(static r => r.Look == DragonKinds.Maw && r.Runs).Sum(static r => Steady(r.Look)) + (_now < _patchesUntil ? Patches : 0);

    private void Comes(Run run, float share)
    {
        if (run.Share == share || share is > 0 and < 1 && Math.Abs(run.Share - share) < 0.04) return;
        if (run.Shares[^1].From >= _now) run.Shares.RemoveAt(run.Shares.Count - 1);
        else if (run.Shares.Count > 1 && run.Shares[1].From < _now - run.Longest) run.Shares.RemoveAt(0);
        run.Shares.Add((_now, share));
        screen.Thins(run.Handle, share);
    }

    /// <summary>Nothing more comes of a stretch on the ground: it burns out.</summary>
    private void Shuts(Run run)
    {
        run.Shut = true;
        Comes(run, 0);
    }

    /// <summary>What lies on the ground and goes next: the farthest first, and of that the oldest; what is still being laid after all the rest.</summary>
    private Run? Worst() => _runs.Where(static r => r.Lies && !r.Fades).OrderBy(static r => r.Runs).ThenByDescending(r => Math.Floor(Away(r) / Step)).ThenBy(static r => r.Born).FirstOrDefault();

    private void Goes(Run worst)
    {
        // Burnt edges go on both sides of a trench, and not on one.
        foreach (var run in _runs)
        {
            if (run != worst && (run.Fades || run.Look != worst.Look || run.Look != DragonKinds.Scar || run.Born != worst.Born || run.At.DistanceTo(worst.At) > Beside)) continue;
            run.FadesSince = _now;
            run.Until = Math.Min(run.Until, _now);
            Shuts(run);
        }
    }

    private double Away(Run run) => _here is { } here ? here.DistanceTo(run.At) : 0;

    /// <summary>How thick something may come that a strike leaves behind: whole under the nearest one, for its oldest goes when it gets too much; under the others as far as there is room for it for good.</summary>
    private float Room(string look, WorldPosition at)
    {
        var strikes = Strikes();
        if (strikes.Count < 2 || strikes[0].At.DistanceTo(at) < Beside) return 1;
        var taken = Kept() + Mouths() + strikes.Concat(Signs()).Sum(static r => Steady(r.Look)) + _runs.Where(static r => r.Lies && r.Runs).Sum(static r => Steady(r.Look) * r.Share);
        return (float)Math.Clamp((Most - taken) / Steady(look), 0, 1);
    }

    public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way) => screen.Jaws(body, out mouth, out way);
    public void Burns(WorldPosition at, double seconds, float metres) => screen.Burns(at, seconds, metres);
    public WorldPosition? Throat(EntityId body) => screen.Throat(body);

    public VfxHandle Begin(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told)
    {
        if (Begins(look, at, turn, size, told, VfxHandle.None) is not { } run) return VfxHandle.None;
        if (run.Lies) _strips[run.Handle] = new(look, size, run);
        return run.Handle;
    }

    /// <param name="asked">The strip that goes on in this one; none: it is the first.</param>
    private Run? Begins(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told, VfxHandle asked)
    {
        var share = look is DragonKinds.Trail or DragonKinds.Trench or DragonKinds.Scar ? Room(look, at) : 1;
        if (share < LeastLaid) return null;
        var handle = screen.Begin(look, at, turn, size, told);
        if (handle.IsNone) return null;
        Run run = new(look, handle, asked.IsNone ? handle : asked, at, _now);
        if (!Parts.ContainsKey(look)) return run;
        _runs.Add(run);
        Comes(run, share);
        return run;
    }

    public void Tell(VfxHandle look, WorldPosition at, Quaternion turn, in BreathTold told)
    {
        if (!_strips.TryGetValue(look, out var strip))
        {
            if (_runs.Find(r => r.Handle == look) is { } one) one.At = at;
            screen.Tell(look, at, turn, told);
            return;
        }
        foreach (var run in _runs)
        {
            if (run.Asked != look || run.Shut) continue;
            run.At = at;
            screen.Tell(run.Handle, at, turn, told);
        }
        // One that had to go is not begun anew at once, or it would come and go at every step.
        if (_now - (strip.Last.Fades ? strip.Last.FadesSince : strip.Last.Born) < StretchFor || Begins(strip.Look, at, turn, strip.Size, told, look) is not { } next) return;
        strip.Last.Until = Math.Min(strip.Last.Until, _now + Overlaps);
        strip.Last = next;
    }

    public void Once(string look, WorldPosition at, Quaternion turn, float size)
    {
        var share = 1f;
        if (look is DragonKinds.Blast or DragonKinds.Breaks)
        {
            var nearest = Strikes() is not [var first, _, ..] || first.At.DistanceTo(at) < Beside;
            // The first blow of the nearest one is whole, whatever there is. A wall may give way without splinters now and then.
            var room = Most - Margin - Pieces(_now) - (look == DragonKinds.Breaks ? Announced() : 0) - (nearest ? 0 : Spare / 2);
            if (!nearest || look == DragonKinds.Breaks) share = (float)Math.Clamp(room / Parts[look].Sum(static p => p.Burst), 0, 1);
            if (look == DragonKinds.Breaks && share < LeastLaid) return;
            share = Math.Max(share, Least);
        }
        // No tree falls without a cause one sees: what lies on the ground makes room for it. Where many fall at once each takes a quarter of what is left, so that the next ones have some too.
        else if (look is DragonKinds.Fells or DragonKinds.Torch) share = (float)Math.Clamp((Most - Margin - Pieces(_now)) / (4 * Parts[look].Sum(static p => p.Burst)), Least, 1);
        if (Parts.ContainsKey(look)) _runs.Add(new(look, VfxHandle.None, VfxHandle.None, at, _now, share));
        screen.Once(look, at, turn, size, share);
    }

    public VfxHandle Fire(WorldPosition mouth, WorldPosition to, float metres, bool splashes) => screen.Fire(mouth, to, metres, splashes);
    public void Aim(VfxHandle fire, WorldPosition mouth, WorldPosition to, float metres, bool splashes) => screen.Aim(fire, mouth, to, metres, splashes);

    public void End(VfxHandle look, bool atOnce)
    {
        if (!_strips.Remove(look))
        {
            if (_runs.Find(r => r.Handle == look) is { } one)
            {
                if (atOnce) _runs.Remove(one);
                else one.Until = _now;
            }
            screen.End(look, atOnce);
            return;
        }
        for (var i = _runs.Count - 1; i >= 0; i--)
        {
            var run = _runs[i];
            if (run.Asked != look) continue;
            if (atOnce)
            {
                screen.End(run.Handle, true);
                _runs.RemoveAt(i);
                continue;
            }
            run.Until = Math.Min(run.Until, _now);
            Shuts(run);
        }
    }

    /// <summary>The mod goes, or everything begins anew: what still burns out goes too. After <see cref="DragonBreaths.End"/>.</summary>
    internal void Stop()
    {
        foreach (var run in _runs)
            if (run.Lies) screen.End(run.Handle, true);
        _runs.Clear();
        _strips.Clear();
        _patchesUntil = double.NegativeInfinity;
    }
}
