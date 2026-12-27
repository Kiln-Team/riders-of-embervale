// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What she does in the air besides flying from one place to the next: hang there on her wings; and in the crater she strikes when she falls on somebody (HuntWay.Dive.cs), and out of it again.</summary>
internal sealed partial class HuntWay
{
    /// <summary>Where the point she turns about hangs; and how long ago she let go of such a place: until her nose is down again.</summary>
    private Vector3 _hangs;
    private bool _hung;
    /// <summary>Where she tipped over, and how she flew there.</summary>
    private (Vector3 From, float Yaw) _tip;
    /// <summary>How far beside the way of her clip she is led, from what to what, and since which second.</summary>
    private Vector3 _led, _leads;
    private float _since;
    /// <summary>Where her feet come to lie, on the ground as it was; and how far under that, now and in the end.</summary>
    private Vector3 _falls;
    private float _deep, _depth;
    /// <summary>The second at which she begins to burst out, and how much higher the ground is where she stands then.</summary>
    private double? _bursts;
    private float _rises;

    // ------------------------------------------------------------------------------------------------------- in the air

    /// <summary>The nose she holds there, degrees up, and the seconds in which she gets there and out of it.</summary>
    internal const float HangsNose = 40, HangsIn = 2.5f;
    private const float HangsPulls = 15;
    /// <summary>Where her feet are from the point she turns about while she hangs there and looks that way.</summary>
    internal static Vector3 HangsFrom(float yaw) => -Vector3.Transform(DragonNumbers.Turns, Level(yaw) * Tipped(HangsNose, 0));
    /// <summary>She comes out of hanging there: until then her clip lets go of it.</summary>
    internal bool LetsGo => _hung && Leg == 0;

    private void Hangs(Vector3 at)
    {
        (_hangs, _hung) = (at, true);
        _falling &= Part == HuntPart.Soars;
        Go(HuntPart.Hovers);
    }

    private DragonOrder Hovers(float seconds, Vector3 at)
    {
        var want = Wanted is { } wanted ? Math.Clamp(3 * Off(Yaw, wanted), -HuntNumbers.HangsTurns, HuntNumbers.HangsTurns) : 0;
        _turns += Math.Clamp(want - _turns, -4 * HuntNumbers.HangsTurns * seconds, 4 * HuntNumbers.HangsTurns * seconds);
        Yaw += _turns * seconds;
        _feet = _hangs + HangsFrom(Yaw);
        // She comes to rest there and isn't stopped.
        var more = _holds.Step(_hangs, at, OnItsWay(seconds), seconds, 8) - _velocity;
        var most = HangsPulls * seconds;
        _velocity += more.Length() > most ? Vector3.Normalize(more) * most : more;
        // At the top of her way up she is tipping over already, and only for a moment hangs there.
        return Hangs(seconds, 0, _falling ? TipsNose(Math.Min(_in, 0.1)) : HangsNose);
    }

    // ------------------------------------------------------------------------------------------------- in her crater

    /// <summary>Between two rows as evenly as through all of them: straight from one to the next would be a jerk at each.</summary>
    private static DragonCarry At(IReadOnlyList<DragonCarry> rows, double t)
    {
        var i = 1;
        while (i < rows.Count - 1 && rows[i].At < t) i++;
        var (a, b) = (rows[i - 1], rows[i]);
        var s = (float)Math.Clamp((t - a.At) / (b.At - a.At), 0, 1);
        float Of(Func<DragonCarry, float> what)
        {
            // How fast it changes at a row: as from the one before it to the one after it.
            float Goes(int k) => k <= 0 || k >= rows.Count - 1 ? 0 : (what(rows[k + 1]) - what(rows[k - 1])) / (rows[k + 1].At - rows[k - 1].At) * (b.At - a.At);
            var (s2, s3) = (s * s, s * s * s);
            // It is falling already as the first of them begins.
            var first = i == 1 && a.Up > 0 ? what(b) - what(a) : Goes(i - 1);
            return what(a) * (2 * s3 - 3 * s2 + 1) + first * (s3 - 2 * s2 + s) + what(b) * (3 * s2 - 2 * s3) + Goes(i) * (s3 - s2);
        }
        return new((float)t, Of(static r => r.Up), Of(static r => r.Ahead), Of(static r => r.Nose));
    }

    private static Vector3 Carried(Vector3 feet, float yaw, in DragonCarry now) =>
        feet + Vector3.UnitY * now.Up + Vector3.Transform(Vector3.UnitZ, Level(yaw)) * now.Ahead + Vector3.Transform(DragonNumbers.Turns, Level(yaw) * Tipped(now.Nose, 0));

    /// <summary>Shared crater/climb-out trajectory from the bomb_land and bomb_out clip tables, scaled by her size.</summary>
    internal static (Vector3 At, Vector3 Feet, float Nose) DivePose(Vector3 falls, float yaw, double t, double? bursts, float deep, float rises, float size = 1)
    {
        var now = bursts is { } out_ && t >= out_ ? At(s_out, t - out_) : At(s_lands, t);
        // The clips know one depth, and go down to it and up from it.
        if (now.Up < 0) now = now with { Up = now.Up * deep / Lies };
        var up = now.Up * size;
        if (bursts is { } began) up += rises * DragonFlight.Soft((float)(t - began - 0.9) / 1.1f);
        var ahead = Vector3.Transform(Vector3.UnitZ, Level(yaw));
        var feet = falls + Vector3.UnitY * up + ahead * (now.Ahead * size);
        return (feet + Vector3.Transform(DragonNumbers.Turns * size, Level(yaw) * Tipped(now.Nose, 0)), feet, now.Nose);
    }

    /// <summary>No hole opens under her, or none so deep: so far under the old ground she comes to lie.</summary>
    internal void LiesIn(float deep) => _depth = Math.Clamp(deep, 0, Lies);
    /// <summary>So deep she lies there.</summary>
    internal float LiesUnder => _deep;

    /// <summary>She bursts out of the hole. How much higher the ground is where she comes to stand.</summary>
    internal void Bursts(float rises)
    {
        if (Part == HuntPart.Bombs && _bursts is null) (_bursts, _rises) = (_in, rises);
    }
    /// <summary>Seconds since she began to; less than nothing: she hasn't.</summary>
    internal double Bursting => Part == HuntPart.Bombs && _bursts is { } since ? _in - since : -1;

    /// <summary>The order that keeps her on a way that changes as quickly as this one. What she is told now is carried out in the step after this one: so it is said for that one, from where she will be then.</summary>
    /// <param name="sooner">So many steps sooner: as she strikes she shall be where the picture of her clip is, and not where it was a step ago.</param>
    private Vector3 Keeps(Func<double, Vector3> way, double t, float seconds, Vector3 at, float sooner) =>
        (way(t + (1 + sooner) * seconds) - way(t + sooner * seconds)) / seconds + (way(t + sooner * seconds) - at - OnItsWay(seconds) * seconds) * MathF.Min(3, DragonHold.PullsMost / seconds);

    /// <summary>In the clip of her blow, in her hole and on her way out: where the point she turns about is, her feet, and her nose.</summary>
    private (Vector3 At, Vector3 Feet, float Nose) InTheHole(double t)
    {
        var now = _bursts is { } out_ && t >= out_ ? At(s_out, t - out_) : At(s_lands, t);
        // The clips know one depth, and go down to it and up from it.
        if (now.Up < 0) now = now with { Up = now.Up * _deep / Lies };
        if (_bursts is { } began) now = now with { Up = now.Up + _rises * DragonFlight.Soft((float)(t - began - 0.9) / 1.1f) };
        var ahead = Vector3.Transform(Vector3.UnitZ, Level(Ends));
        return (Carried(_falls, Ends, now), _falls + Vector3.UnitY * now.Up + ahead * now.Ahead, now.Nose);
    }

    private DragonOrder Bombs(float seconds, Vector3 at)
    {
        if (_in > s_lands[^1].At) _deep += (_depth - _deep) * MathF.Min(1, 4 * seconds);
        else _deep = _depth;
        var (place, feet, nose) = InTheHole(_in);
        _feet = feet;
        if (_in < s_lands[^1].At)
        {
            _velocity = Keeps(t => InTheHole(t).At, _in, seconds, at, 1);
            nose = InTheHole(_in + seconds).Nose;
            _holds.Ends();
        }
        else
        {
            // Until the hole is really there the ground holds her up; she falls into it as soon as it opens.
            if (_bursts is null && at.Y - place.Y > 0.15f) _holds.Ends();
            _velocity = _holds.Step(place, at, OnItsWay(seconds), seconds, 30);
        }
        // The clip throws her round faster than she turns by herself.
        Yaw = Ends;
        _attitude = Level(Yaw) * Tipped(nose, 0);
        (_bank, _nose) = (0, nose);
        if (_bursts is { } began && _in - began >= s_out[^1].At) Go(HuntPart.Stands);
        return new(_velocity, _attitude, 0, nose);
    }
}
