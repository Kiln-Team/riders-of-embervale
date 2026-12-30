// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal interface IMannersHost
{
    EntityTransform? TransformOf(EntityId horse);
    EntityId RiderOf(EntityId horse);
    /// <summary>Whether the horse floats: no hoof reaches the ground.</summary>
    bool Swims(EntityId horse);
    /// <summary>Metres of water over a place, 0 where it is dry; null when the world can't say it right now.</summary>
    double? Depth(WorldPosition feet);
    /// <summary>It has a foe in mind: no time to graze.</summary>
    bool Fights(HorseBody horse);
    PetOrder? OrderOf(HorseBody horse);
    /// <summary>Plays one of the horse's own clips once; null when this game can't (yet).</summary>
    IDisposable? Play(EntityId horse, string clip, int priority);
}

/// <summary>
/// What a horse does of itself, over the gaits that the engine and Kiln's gait driver play: it gets up when it was helped up, blows hard
/// after a gallop once its rider is off, and looks about or grazes when nothing is asked of it. A step of its legs ends any of these at once.
/// What it does for want of anything better also ends when somebody wants something of it, and doesn't begin before that is settled: Kiln
/// hands a body over (to an order, to a rider, back from either) only once its action has ended, and after five seconds of waiting gives
/// up and replaces the body.
/// </summary>
internal sealed class HorseManners(IMannersHost host, Random random)
{
    /// <summary>For a horse without a <see cref="HorseWind"/>: seconds of gallop that leave it out of breath, and seconds after which it
    /// has it back (as the sounds have it).</summary>
    internal const double WindedAfter = 4, RestedAfter = 10;
    /// <summary>Seconds a horse stands before it looks about or grazes, and then between two of these.</summary>
    internal const double IdleLeast = 12, IdleMost = 30;
    /// <summary>Seconds it stands and does nothing of itself after somebody wanted something of it: by then Kiln has handed its body over.</summary>
    internal const double ListensFor = 1;
    /// <summary>A body that was just made needs a moment before a clip can start on it.</summary>
    private const double RiseTries = 1;

    private sealed class One(HorseBody body)
    {
        internal HorseBody Body { get; } = body;
        internal GaitMeter Gait { get; } = new(body.Mount.Gaits);
        internal string? Doing;
        internal IDisposable? Clip;
        internal double Left, Still, Idle, Galloped, SinceGallop = double.PositiveInfinity;
        /// <summary>Seconds until it stands; above zero nobody gets on.</summary>
        internal double Rising;
        internal double Tries;
        /// <summary>Above zero it does nothing of itself.</summary>
        internal double Listens;
        internal PetOrder? Order;
    }

    private readonly Dictionary<EntityId, One> _horses = [];

    internal int Count => _horses.Count;

    /// <summary>The breath of a horse: it blows hard when that is used up in part, however long the gallop was.</summary>
    internal Func<EntityId, HorseWind?> WindOf { get; set; } = static _ => null;
    /// <summary>True when a staying mount is lying down or sleeping so standing idles do not interrupt it.</summary>
    internal Func<EntityId, bool>? Resting { get; set; }

    internal void Add(HorseBody body)
    {
        Remove(body);
        _horses[body.Horse] = new One(body) { Idle = NextIdle() };
    }

    internal void Remove(HorseBody body)
    {
        if (_horses.Remove(body.Horse, out var one)) End(one);
    }

    internal void Reset()
    {
        foreach (var one in _horses.Values) SaddleCoordinator.Quietly(() => End(one));
        _horses.Clear();
    }

    /// <summary>It was helped up: its new body lies as the old one did, and stands up.</summary>
    internal void Rise(HorseBody body)
    {
        if (_horses.TryGetValue(body.Horse, out var one) && body.Mount.Habits.Rise is { } rise) (one.Rising, one.Tries) = (rise.Seconds, RiseTries);
    }

    /// <summary>Somebody wants something of it: an order, or a ride.</summary>
    internal void Attend(EntityId horse)
    {
        if (_horses.TryGetValue(horse, out var one)) Listen(one, ListensFor);
    }

    /// <summary>The clip of what it does of itself right now, or null.</summary>
    internal string? DoingOf(EntityId horse) => _horses.GetValueOrDefault(horse)?.Doing;

    internal bool IsRising(EntityId horse) => _horses.TryGetValue(horse, out var one) && one.Rising > 0;

    internal void Tick(SaddleTick tick)
    {
        foreach (var one in _horses.Values) Tick(one, tick);
    }

    private void Tick(One one, SaddleTick tick)
    {
        var seconds = tick.DeltaSeconds;
        if (host.TransformOf(one.Body.Horse) is not { } body)
        {
            End(one);
            one.Gait.Reset();
            return;
        }
        if (one.Rising > 0)
        {
            GetUp(one, seconds);
            return;
        }
        var gait = one.Gait.Observe(body.Position, tick.Step, seconds, body.YawDegrees);
        if (gait == HorseGait.Gallop)
        {
            if (one.SinceGallop > RestedAfter) one.Galloped = 0;
            (one.Galloped, one.SinceGallop) = (one.Galloped + seconds, 0);
        }
        else one.SinceGallop += seconds;

        if (one.Doing is not null)
        {
            one.Left -= seconds;
            // What it does gives way to its legs.
            if (one.Left <= 0 || gait != HorseGait.Standing) End(one);
        }
        else one.Listens -= seconds;
        if (Wanted(one) is > 0 and var listens) Listen(one, listens);
        if (gait != HorseGait.Standing)
        {
            one.Still = 0;
            return;
        }
        one.Still += seconds;
        if (one.Doing is not null || one.Listens > 0 || Resting?.Invoke(one.Body.Horse) == true) return;
        var habits = one.Body.Mount.Habits;
        var winded = habits.Winded is not null && (WindOf(one.Body.Horse) is { } wind ? one.Galloped > 0 && wind.Winded : one.Galloped >= WindedAfter && one.SinceGallop <= RestedAfter);
        if (!winded && one.Still < one.Idle) return;
        // Its own clips stand on the ground: nothing of itself while it treads water.
        if (host.Swims(one.Body.Horse)) return;
        if (winded)
        {
            one.Galloped = 0;
            Do(one, habits.Winded!);
        }
        else
        {
            if (Any(habits.Idles, body.Position) is { } idle) Do(one, idle);
            (one.Still, one.Idle) = (0, one.Left + NextIdle());
        }
    }

    /// <summary>One of the things it does for want of anything better: any of them, but with its nose in the water none that goes to the ground.</summary>
    private Move? Any(IReadOnlyList<Habits.Idle> idles, WorldPosition at)
    {
        if (idles.Count == 0) return null;
        var idle = idles[random.Next(idles.Count)];
        return idle.Water is not { } most || host.Depth(at) <= most ? idle.Move : idles.FirstOrDefault(i => i.Water is null)?.Move;
    }

    private void GetUp(One one, double seconds)
    {
        if (one.Clip is null && one.Tries > 0)
        {
            one.Tries -= seconds;
            Do(one, one.Body.Mount.Habits.Rise!);
            if (one.Clip is null)
            {
                // Without its clip it just stands there: then nobody has to wait for it either.
                if (one.Tries <= 0) one.Rising = 0;
                return;
            }
        }
        one.Rising -= seconds;
        if (one.Rising <= 0) End(one);
    }

    /// <summary>For how long it has to listen from now on, or 0: it has a foe in mind, someone in the saddle (Kiln lets no body jump while
    /// a clip runs on it), or a new order. This mod's own orders say so before they are given (<see cref="Attend"/>).</summary>
    private double Wanted(One one)
    {
        // Kiln has the body back from the game's AI only once its last blow is over.
        if (host.Fights(one.Body)) return (one.Body.Mount.Fights.Front?.Lasts ?? 0) + ListensFor;
        var before = one.Order;
        one.Order = host.OrderOf(one.Body);
        return one.Order != before || !host.RiderOf(one.Body.Horse).IsNone ? ListensFor : 0;
    }

    private static void Listen(One one, double seconds)
    {
        (one.Listens, one.Still) = (Math.Max(one.Listens, seconds), 0);
        if (one.Doing is not (null or HorseClips.Rise)) End(one);
    }

    private void Do(One one, Move move)
    {
        if (host.Play(one.Body.Horse, move.Sequence, HorseClips.OfItself) is not { } playing) return;
        (one.Doing, one.Clip, one.Left) = (move.Clip, playing, move.Seconds);
    }

    private static void End(One one)
    {
        var clip = one.Clip;
        (one.Doing, one.Clip, one.Left) = (null, null, 0);
        clip?.Dispose();
    }

    private double NextIdle() => IdleLeast + random.NextDouble() * (IdleMost - IdleLeast);
}
