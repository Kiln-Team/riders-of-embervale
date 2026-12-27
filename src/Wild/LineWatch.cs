// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How long a word takes to a player's game and back. Whoever has to answer a sign in half a second would lose that time: their sign comes so much sooner instead. Measured with the signs themselves: each has a
/// number, and the player's game says it back as soon as the sign is on the screen. Nothing here knows the game.
/// </summary>
internal sealed class LineWatch
{
    /// <summary>More than this is no line, and no game that says nothing: nobody gets more time than that.</summary>
    internal const double Most = 0.3;
    /// <summary>It goes by the slowest of so many answers.</summary>
    private const int Keeps = 3;

    private readonly Queue<double> _took = new();
    private double _clock, _askedAt;
    private byte _asked;
    private bool _open;

    /// <summary>Seconds there and back; 0 as long as nothing has come back.</summary>
    internal double Seconds { get; private set; }

    internal void Step(double seconds) => _clock += seconds;

    /// <summary>A sign goes out in this step.</summary>
    internal void Asks(byte number) => (_asked, _askedAt, _open) = (number, _clock, true);

    /// <summary>Their game: that one is on the screen.</summary>
    internal void Answers(byte number)
    {
        if (!_open || number != _asked) return;
        _open = false;
        _took.Enqueue(Math.Clamp(_clock - _askedAt, 0, Most));
        if (_took.Count > Keeps) _took.Dequeue();
        Seconds = _took.Max();
    }
}
