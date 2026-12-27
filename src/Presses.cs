// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// What presses on something of the game's own around the player, on this screen: its water (<see cref="LiveWaterPresses"/>) or its grass (<see cref="LiveGrassPresses"/>). For each of them the game has an effect without a
/// picture that does nothing else: one cone, strongest in the middle, at every picture. What comes of it is the game's.
/// </summary>
internal interface IPresses
{
    /// <summary>There may be some soon: the first of an effect that isn't loaded comes late.</summary>
    void Loads();
    /// <summary>So many more there may be now.</summary>
    int Free { get; }
    /// <summary>One that stays until it is ended. How wide and how strong it is can't be changed afterwards, only where.</summary>
    /// <param name="strength">What it adds at each picture in the middle. Of water: 1 is 0.25 m down, below 0 it lifts. Of grass: 1 lays it 45 degrees over, away from the middle; below 0 towards it.</param>
    /// <param name="fades">Seconds it fades once it is ended, if it isn't taken away at once.</param>
    VfxHandle Begin(WorldPosition at, float radius, float strength, float fades);
    /// <returns>False: it isn't there any more, and needs no end.</returns>
    bool Move(VfxHandle press, WorldPosition to);
    void End(VfxHandle press, bool atOnce);
}

/// <summary>Those that come once, lie still, and go when their time is over.</summary>
internal sealed class StillPresses(IPresses player)
{
    private readonly List<(double Until, VfxHandle Press)> _all = [];

    internal int Many => _all.Count;

    /// <param name="inner">As wide as this there is a second one in it, so strong: the two are there together or not at all. 0: none.</param>
    /// <returns>False: there is no room.</returns>
    internal bool Lays(WorldPosition at, double wide, double strong, double fades, double until, double inner = 0, double innerStrong = 0)
    {
        if (player.Begin(at, (float)wide, (float)strong, (float)fades) is not { IsNone: false } press) return false;
        if (inner > 0)
        {
            if (player.Begin(at, (float)inner, (float)innerStrong, (float)fades) is not { IsNone: false } other)
            {
                player.End(press, true);
                return false;
            }
            _all.Add((until, other));
        }
        _all.Add((until, press));
        return true;
    }

    /// <summary>At every step.</summary>
    internal void Step(double now, bool atOnce = false)
    {
        for (var i = _all.Count - 1; i >= 0; i--)
            if (now >= _all[i].Until)
            {
                player.End(_all[i].Press, atOnce);
                _all.RemoveAt(i);
            }
    }

    internal void Ends()
    {
        foreach (var (_, press) in _all) player.End(press, false);
        _all.Clear();
    }
}

/// <summary>Plays one such effect through Kiln.Vfx, on this screen alone.</summary>
/// <param name="many">All there are of it on this screen, whoever makes them.</param>
/// <param name="room">No more than so many of them at once.</param>
/// <param name="without">What there isn't, if it can't be played.</param>
internal abstract class LivePresses(Logger log, VfxId effect, LivePresses.Count many, int room, string without) : IPresses
{
    internal sealed class Count
    {
        /// <summary>One that fades still is one of them, for about so many seconds.</summary>
        private const double Fades = 0.25;
        private readonly Lock _lock = new();
        private readonly Queue<double> _fading = [];
        private int _many;

        internal int Now
        {
            get
            {
                lock (_lock)
                {
                    while (_fading.TryPeek(out var until) && AirRush.Now >= until) _fading.Dequeue();
                    return _many + _fading.Count;
                }
            }
        }

        internal void Counts(int more, bool fades = false)
        {
            lock (_lock)
            {
                _many = Math.Max(0, _many + more);
                if (fades) _fading.Enqueue(AirRush.Now + Fades);
            }
        }
    }

    private bool _said;

    public int Free => room - many.Now;

    public void Loads()
    {
        try { Vfx.Preload(effect); }
        catch (Exception e) when (e is not OutOfMemoryException) { Say(e); }
    }

    public VfxHandle Begin(WorldPosition at, float radius, float strength, float fades)
    {
        // One that is no number, or as wide as nothing, would spoil the whole of what the game keeps of it, for good.
        if (!(float.IsFinite(strength) && radius is >= 0.1f and <= 60 && fades is >= 0.02f and <= 5) || Free <= 0) return VfxHandle.None;
        try
        {
            if (!Vfx.Available || !Vfx.MoveAvailable) return VfxHandle.None;
            var press = Vfx.PlayAt(effect, at, parameters: new VfxParams().Set("radius", radius).Set("strength", strength).Set("lifetime", fades), lifetime: Vfx.UntilStopped);
            if (!press.IsNone) many.Counts(1);
            return press;
        }
        // An error here takes the water or the grass away, and not the mod after five of them.
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Say(e);
            return VfxHandle.None;
        }
    }

    private void Say(Exception e)
    {
        if (!_said) log.Info($"{without}: {e.Message}");
        _said = true;
    }

    public bool Move(VfxHandle press, WorldPosition to)
    {
        if (Vfx.Move(press, to) != VfxMoveResult.NotFound) return true;
        many.Counts(-1);
        return false;
    }

    public void End(VfxHandle press, bool atOnce)
    {
        many.Counts(-1, !atOnce);
        Vfx.Stop(press, atOnce);
    }
}
