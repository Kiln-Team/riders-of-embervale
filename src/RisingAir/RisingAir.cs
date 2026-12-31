// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>A vertical column in world metres, strength in m/s up. A nest can last until removed.</summary>
internal readonly record struct AirColumn(WorldPosition Foot, WorldPosition Top, double Radius, double Strength, double Seconds, EntityId Maker)
{
    internal bool Valid => double.IsFinite(Foot.X) && double.IsFinite(Foot.Y) && double.IsFinite(Foot.Z) &&
        double.IsFinite(Top.Y) && Top.Y > Foot.Y && double.IsFinite(Radius) && Radius > 0 &&
        double.IsFinite(Strength) && Strength > 0 && Seconds > 0;

    // The same linear edges as the game's glider. Of the two ends the softer one counts.
    internal double Edge => Radius * 0.4;
    internal double Bottom => Math.Min(2, (Top.Y - Foot.Y) * 0.2);
    internal double Ceiling => Math.Min(8, (Top.Y - Foot.Y) * 0.25);

    internal double LiftAt(WorldPosition at)
    {
        if (at.Y <= Foot.Y || at.Y >= Top.Y) return 0;
        var (x, z) = (at.X - Foot.X, at.Z - Foot.Z);
        var squared = x * x + z * z;
        if (squared >= Radius * Radius) return 0;
        var side = Math.Min(1, (Radius - Math.Sqrt(squared)) / Edge);
        var ends = Math.Min((at.Y - Foot.Y) / Bottom, (Top.Y - at.Y) / Ceiling);
        return Strength * side * Math.Min(1, ends);
    }
}

/// <summary>All the currents of one world, on the server tick thread. Where they meet only the strongest counts.</summary>
internal sealed partial class RisingAir
{
    private sealed class Current(int id, AirColumn air)
    {
        internal readonly int Id = id;
        internal readonly AirColumn Air = air;
        internal double Left = air.Seconds;
        internal AirCurrent? Gliders;
        internal double ShareIn, MarkIn;
        /// <summary>The wind up a cliff. It carries an animal that soars, not a player's glider.</summary>
        internal bool Ridge;
    }

    private readonly List<Current> _currents = [];
    private int _last;
    private bool _enabled = true;

    /// <summary>Zero for a column that cannot blow.</summary>
    internal int Add(AirColumn air)
    {
        if (!air.Valid) return 0;
        _currents.Add(new(++_last, air));
        return _last;
    }

    internal void Remove(int id)
    {
        for (var i = _currents.Count - 1; i >= 0; i--)
            if (_currents[i].Id == id)
            {
                End(i);
                return;
            }
    }

    private void End(int i)
    {
        _currents[i].Gliders?.Dispose();
        _currents.RemoveAt(i);
    }

    internal void Reset()
    {
        _near.Clear();
        _flyers.Clear();
        _enabled = true;
        _lookIn = _probeIn = 0;
        for (var i = _currents.Count - 1; i >= 0; i--) End(i);
    }

    internal void Tick(double seconds, bool enabled = true, bool gliders = false)
    {
        _enabled = enabled;
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        for (var i = _currents.Count - 1; i >= 0; i--)
        {
            var current = _currents[i];
            current.MarkIn -= seconds;
            if ((current.Left -= seconds) <= 0) End(i);
            else if (!enabled || !gliders)
            {
                current.Gliders?.Dispose();
                (current.Gliders, current.ShareIn) = (null, 0);
            }
            else if (!current.Ridge && (current.ShareIn -= seconds) <= 0) Share(current);
        }
    }

    internal double LiftAt(WorldPosition at)
    {
        if (!_enabled) return 0;
        var best = 0.0;
        foreach (var current in _currents)
            best = Math.Max(best, current.Air.LiftAt(at) * Math.Min(1, current.Left / Fade));
        return best;
    }
}
