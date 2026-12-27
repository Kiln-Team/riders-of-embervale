// SPDX-License-Identifier: MIT
// The player's own keys for riding. Kiln can say when the game's Sprint, Jump, Dodge or Sneak goes down (GameInput), which way the
// game's movement goes (MoveKeys) and which key went down (KeyInput), but not which key is bound to what, so the two are matched in
// time: the key pressed just before an action is one vote for it, and a key with a clear lead is that action's key. A player's first
// steps teach it; until then the text names the action, and a picture of a key shows the one the game comes with. A key that is a
// mouse button is never learned (a mod may only read those by taking them from the game), so that action stays named.
namespace WarHorse;

internal enum RideAction { Sprint, Jump, Dodge, Sneak, Interact, Forward, Back, Left, Right }

internal sealed class KeyLearner
{
    /// <summary>The game reads a key within a step or two of the window seeing it.</summary>
    private const long MatchMs = 120;

    /// <summary>Two agreeing presses, and twice the next key's: one coincidence never names a key.</summary>
    private const int Enough = 2;

    private readonly Lock _gate = new();
    private readonly Dictionary<RideAction, Dictionary<uint, int>> _votes = [];
    private uint _key;
    private long _at;

    /// <summary>A keyboard key went down (window thread).</summary>
    internal void KeyDown(uint code, long nowMs)
    {
        lock (_gate) (_key, _at) = (code, nowMs);
    }

    /// <summary>The game saw <paramref name="action"/> go down (main thread).</summary>
    internal void Pressed(RideAction action, long nowMs)
    {
        lock (_gate)
        {
            if (_key == 0 || nowMs - _at > MatchMs) return;
            Votes(action, _key);
            _key = 0;
        }
    }

    /// <summary>It was seen for this one key alone that it is <paramref name="action"/>'s (any thread).</summary>
    internal void Does(RideAction action, uint code)
    {
        lock (_gate) Votes(action, code);
    }

    private void Votes(RideAction action, uint code)
    {
        var votes = _votes.TryGetValue(action, out var v) ? v : _votes[action] = [];
        votes[code] = votes.GetValueOrDefault(code) + 1;
    }

    /// <summary>The key the game comes with, for those that are shown as a key. The others are only ever named.</summary>
    internal static uint? Usual(RideAction action) => action switch
    {
        RideAction.Forward => 'W',
        RideAction.Left => 'A',
        RideAction.Back => 'S',
        RideAction.Right => 'D',
        RideAction.Sprint => 0x10,
        RideAction.Jump => 0x20,
        RideAction.Interact => 'E',
        _ => null,
    };

    /// <summary>The key code learned for <paramref name="action"/>, or null while it is not clear.</summary>
    internal uint? KeyFor(RideAction action)
    {
        lock (_gate)
        {
            if (!_votes.TryGetValue(action, out var votes)) return null;
            var (best, count, next) = (0u, 0, 0);
            foreach (var (key, n) in votes)
                if (n > count) (best, count, next) = (key, n, count);
                else if (n > next) next = n;
            return count >= Enough && count >= 2 * next ? best : null;
        }
    }
}
