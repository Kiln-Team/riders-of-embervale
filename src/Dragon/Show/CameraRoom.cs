// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>Near a dragon that fights, the camera stands farther back and a little higher, so that her wings are in the picture. When it does, and how far it is on the way.</summary>
internal sealed class CameraRoom
{
    /// <summary>Metres farther from the player, and metres higher.</summary>
    internal const double Back = 3, Up = 0.6;
    /// <summary>Seconds to go out, to come back, and to come back for something that needs the game's own view.</summary>
    internal const double ComesIn = 1.2, GoesOut = 2, Hurries = 0.25;
    /// <summary>Seconds after such a thing before it goes out again: between two arrows it doesn't go to and fro.</summary>
    internal const double Rests = 1.5;

    private double _far, _at, _restsUntil, _distance, _height;

    /// <summary>It is not where the game's own is.</summary>
    internal bool Any => _far > 0;

    /// <param name="near">A dragon fights close by (the server's word).</param>
    /// <param name="own">Something needs the game's own view: a saddle, a menu, death, an aimed weapon, or the player doesn't want this.</param>
    /// <param name="game">Where the game's own camera stands: metres from the character, and how far above their feet what it looks at is. Null: it is no camera behind a character.</param>
    /// <returns>Where the camera is to stand; null: where the game's own does.</returns>
    internal (double Distance, double Height)? Step(double now, bool near, bool own, (double Distance, double Height)? game)
    {
        var since = now - _at;
        // Long not asked: another fight, or another world.
        if (since > 1) (_far, since) = (0, 0);
        var seconds = Math.Clamp(since, 0, 0.1);
        _at = now;
        if (own) _restsUntil = now + Rests;
        if (game is not { } there)
        {
            _far = 0;
            return null;
        }
        if (near && now >= _restsUntil)
        {
            if (_far <= 0) (_distance, _height) = there;
            // With a wall behind the player the game's camera is nearer than it likes: what counts is how far it stands with room.
            _distance = Math.Max(_distance, there.Distance);
            _far = Math.Min(1, _far + seconds / ComesIn);
        }
        else _far = Math.Max(0, _far - seconds / (own ? Hurries : GoesOut));
        if (_far <= 0) return null;
        // It begins and ends softly. From where the game's camera is now: on the way back the two meet.
        var share = _far * _far * (3 - 2 * _far);
        return (there.Distance + share * (_distance + Back - there.Distance), there.Height + share * (_height + Up - there.Height));
    }
}
