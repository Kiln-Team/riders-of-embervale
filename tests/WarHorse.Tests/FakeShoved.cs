// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A body as the game moves one: it is somebody else's for two steps, on the ground it goes as it is told and forgets any speed that is written to it, a jump takes a step to begin, and in the air it falls at 25 m/s².</summary>
internal sealed class FakeShoved(EntityId horse, bool canJump = true) : IShovedBody
{
    internal const double JumpsAt = 9.6, Falls = 25, Walks = 1.8;
    internal EntityId Horse => horse;
    internal Vector2 At { get; private set; }
    internal double Up { get; private set; }
    internal double Highest { get; private set; }
    internal bool Free { get; private set; }
    internal int Jumps { get; private set; }
    internal bool Taken { get; set; }
    private Vector2 _speed, _told;
    private double _rises;
    private int _asked, _steps;
    private bool _off;

    public bool? Obeys => Taken || Free ? null : _steps >= 2;
    public bool? InAir => _off;

    public bool Goes(Vector2 way, bool jumps)
    {
        Assert.True(Obeys);
        if (jumps && !canJump) return false;
        _told = way;
        if (jumps) (_asked, Jumps) = (2, Jumps + 1);
        return true;
    }

    public void Flies(Vector2 to, double? up)
    {
        Assert.False(Free);
        (_speed, _rises) = (to, up ?? _rises);
    }

    public void Dispose() => Free = true;

    internal void Passes(double seconds)
    {
        _steps++;
        // The walk of the game says how fast it goes, whatever is written there.
        if (!_off) (_speed, _rises) = (_told * (float)Walks, 0);
        if (_asked > 0 && --_asked == 0) (_off, _rises) = (true, JumpsAt);
        _told = default;
        At += _speed * (float)seconds;
        if (!_off) return;
        Up += _rises * seconds;
        _rises -= Falls * seconds;
        Highest = Math.Max(Highest, Up);
        if (Up <= 0) (_off, Up) = (false, 0);
    }
}
