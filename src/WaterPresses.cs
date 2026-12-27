// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>How strong a press has to be for so much water. Measured with the game's own effect and its own sum, out/dragon/water/NOTES.md.</summary>
internal static class WaterPress
{
    /// <summary>The effect breathes by itself, as wide and as strong as this in the middle of it.</summary>
    internal const double Strong = 0.65, Wide = 0.85;
    /// <summary>It begins softly within so many seconds: as if it began whole a third of them later.</summary>
    internal const double Soft = 0.2, Late = Soft / 3;
    /// <summary>The game takes no more than 2 at one place and one picture from all of them together. Two that lie in each other for a ring are each far stronger than what is left of them.</summary>
    internal const double Most = 1.9;
    /// <summary>And weaker than this it isn't worth one of them.</summary>
    internal const double Least = 0.002;

    /// <summary>One that comes once and lies still.</summary>
    /// <param name="deep">How deep in the middle, in quarters of a metre; below 0: how high.</param>
    /// <param name="pictures">Pictures a second.</param>
    internal static double Once(double deep, double lasts, double fades, double pictures) => Cut(deep / (pictures * Whole(lasts, fades) * Strong));

    /// <summary>One that is drawn over the water and leaves a furrow so deep behind it.</summary>
    internal static double Drawn(double deep, double radius, double speed, double pictures) => Cut(deep * speed / (pictures * 0.55 * radius));

    /// <summary>One that jumps to another place every so many seconds.</summary>
    internal static double Jumps(double deep, double stays, double pictures) => Cut(deep / (pictures * stays * Strong));

    /// <summary>A press that is no number would spread over the whole of the game's water and stay there: rather none.</summary>
    private static double Cut(double strength) => double.IsFinite(strength) ? Math.Clamp(strength, -Most, Most) : 0;

    /// <summary>As wide as one has to be that goes so fast, for a furrow and not a row of holes: a press counts once at each picture, and at its narrowest it still has to reach the place of the last one.</summary>
    internal static double Joins(double radius, double speed, double pictures) => Math.Max(radius, Math.Min(Widest * radius, speed / (pictures * Narrow)));
    private const double Narrow = 0.8, Widest = 2.5;

    /// <summary>The seconds at full strength that it is worth from its soft beginning to its end.</summary>
    internal static double Whole(double lasts, double fades)
    {
        var x = Math.Clamp(lasts / Soft, 0, 1);
        return Math.Max(0.02, (lasts > Soft ? lasts - Late : lasts * x * (1 - x / 3)) + 0.7 * fades * (1 - (1 - x) * (1 - x)));
    }
}

/// <summary>How many pictures a second there are: a press counts once at each. As they come now, but not after every one that is late; the first ones say it soon.</summary>
internal struct PictureRate()
{
    /// <summary>Seconds without a picture after which it begins anew: what stood for the last one is over.</summary>
    internal const double Breaks = 0.25;
    private double _last = double.NaN, _picture = 1 / 60.0, _seen;

    internal readonly double Pictures => 1 / _picture;

    /// <returns>Seconds since the last one; not a number at the first.</returns>
    internal double Next(double now)
    {
        var passed = now - _last;
        _last = now;
        if (passed is > 0 and < Breaks)
        {
            _seen += passed;
            _picture += (Math.Clamp(passed, 1 / 500.0, 0.1) - _picture) * (1 - Math.Exp(-passed / Math.Min(0.5, _seen / 3)));
        }
        return passed;
    }

    /// <summary>
    /// Whoever is moved with the pictures isn't drawn any more: gone, out of sight, somewhere else. What is made to be drawn over the water digs a hole where it stands still, a metre deep in a third of a second, and the
    /// sooner the faster they were: so it is over after the time they need for three metres.
    /// </summary>
    internal readonly bool Stands(double now, double speed) => !(now - _last <= Math.Max(2.5 * _picture, Math.Min(0.1, 3 / Math.Max(speed, 1))));
}

/// <summary>
/// One press that goes along with whoever makes it. How strong and how wide it is can't be changed while it is there, so another one takes its place when it ought to be otherwise: it begins softly, and the old one
/// stays until it would have been there whole.
/// </summary>
internal sealed class HeldPress
{
    /// <summary>Laid anew when it ought to be so much stronger, weaker or wider than it was begun with, but no sooner than so many seconds after it was. One that is more than twice as strong as it ought to be doesn't wait so long.</summary>
    private const double Differs = 0.25, Again = 0.35, Soon = 0.1;

    private VfxHandle _now = VfxHandle.None, _before = VfxHandle.None;
    private WorldPosition _at;
    private double _strong, _wide, _beganAt = double.NegativeInfinity, _endsAt;

    internal int Many => (_now.IsNone ? 0 : 1) + (_before.IsNone ? 0 : 1);

    /// <summary>At every picture.</summary>
    internal void Moves(IPresses player, WorldPosition at)
    {
        if (at == _at) return;
        _at = at;
        // The world ended under it, or the game took it away: another one begins at the next step.
        if (!_now.IsNone && !player.Move(_now, at)) _now = VfxHandle.None;
        if (!_before.IsNone && !player.Move(_before, at)) _before = VfxHandle.None;
    }

    /// <summary>At every step.</summary>
    /// <param name="wants">How strong it ought to be; 0: not there.</param>
    /// <param name="room">There is room for another one now, and <paramref name="turn"/>: it is this one's turn. Until then the old one stays; one that is far too strong doesn't wait for its turn, and goes if there is no room.</param>
    /// <returns>Another one has begun in the place of an old one.</returns>
    internal bool Keeps(IPresses player, double now, double wants, double wide, double fades, WorldPosition at, bool room = true, bool turn = true)
    {
        if (!_before.IsNone && now >= _endsAt) Ends(player, ref _before);
        if (!(Math.Abs(wants) >= WaterPress.Least))
        {
            Ends(player);
            return false;
        }
        var (there, far) = (!_now.IsNone, false);
        if (there)
        {
            far = Math.Abs(_strong) > 2 * Math.Abs(wants) || _strong * wants < 0;
            if (!far && Math.Abs(wants - _strong) <= Differs * Math.Abs(_strong) && Math.Abs(wide - _wide) <= Differs * _wide) return false;
        }
        if (now - _beganAt < (far ? Soon : Again) || there && !far && !turn) return false;
        var next = VfxHandle.None;
        if (room)
        {
            _beganAt = now;
            next = player.Begin(at, (float)wide, (float)wants, (float)fades);
        }
        if (next.IsNone)
        {
            // What is too strong doesn't stay until there is room.
            if (far) Ends(player);
            return false;
        }
        Ends(player, ref _before);
        (_before, _endsAt, _now) = (_now, now + WaterPress.Late, next);
        (_at, _strong, _wide) = (at, wants, wide);
        return there;
    }

    /// <summary>All of it, at once.</summary>
    internal void Ends(IPresses player)
    {
        Ends(player, ref _before);
        Ends(player, ref _now);
    }

    private static void Ends(IPresses player, ref VfxHandle press)
    {
        if (!press.IsNone) player.End(press, true);
        press = VfxHandle.None;
    }
}

/// <summary>
/// What presses on the surface of the game's own water, on this screen: rings, and a wake that stays behind, are the game's. It keeps a square of 64 m around the player, shows 32 m to each side, and takes no more than 128 cones
/// from everything together. Of the height it knows nothing: a cone presses on whatever water lies below or above it.
/// </summary>
/// <param name="room">No more than so many at once on this screen, whoever makes them: <see cref="Dragons"/> or <see cref="Swimmers"/>.</param>
internal sealed class LiveWaterPresses(Logger log, int room) : LivePresses(log, Press, s_many, room, "The game's own water isn't moved here")
{
    /// <summary>The game's own effect. It has no picture, and nobody sees it over land.</summary>
    internal static readonly VfxId Press = VfxId.Of(new Guid("c3bc4b12-1e7b-4464-be8b-2193c32fca4a"));
    /// <summary>The game takes 128 from everything together, and its own swimmers and splashes need some. The animals that swim have some that no dragon takes from them.</summary>
    internal const int Dragons = 88, Swimmers = 100;
    private static readonly Count s_many = new();
}
