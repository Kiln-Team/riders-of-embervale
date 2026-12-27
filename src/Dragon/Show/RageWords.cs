// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The sender's and receiver's clocks need not have the same origin. The fastest delivery
/// seen so far estimates the difference, allowing half a round trip when Kiln knows it.</summary>
internal sealed class MessageClock
{
    private double _offset = double.PositiveInfinity;

    internal double Age(double sent, double received, double roundTrip)
    {
        var apart = received - sent;
        _offset = Math.Min(_offset, apart - roundTrip / 2);
        return apart - _offset;
    }

    internal void Reset() => _offset = double.PositiveInfinity;
}

/// <summary>A sign that counts down on the server's clock. Only these few signs need the extra timestamp.</summary>
internal readonly record struct RageWord(double Sent, DragonFeltWord Sign) : INetMessage<RageWord>
{
    public void Encode(NetWriter w) => Sign.Encode(w.Double(Sent));
    public static RageWord Decode(ref NetReader r) => new(r.Double(), DragonFeltWord.Decode(ref r));

    internal static bool Times(DragonDoes what) => what is DragonDoes.Charges or DragonDoes.Tops or DragonDoes.Bomb or DragonDoes.RedSky;
}

/// <summary>Only the present hunt's warnings, for players who join after they were sent.
/// The seconds left come from the hunt, which can have slept while nobody was there.</summary>
internal sealed class RageSays
{
    private DragonFeltWord? _sky, _charge, _top, _place;
    private double _sent;

    internal RageWord Says(DragonFeltWord word, double now)
    {
        switch (word.What)
        {
            case DragonDoes.RedSky:
                _sky = word.Phase == DragonPhase.Over ? null : word;
                break;
            case DragonDoes.Charges when word.Phase == DragonPhase.Sign:
                _charge = word;
                break;
            case DragonDoes.Tops when word.Phase != DragonPhase.Over:
                _top = word;
                break;
            case DragonDoes.Bomb when word.Phase == DragonPhase.Sign:
                _place = word;
                break;
            case DragonDoes.Charges when word.Phase == DragonPhase.Now:
                break; // A late arrival sees the charge, never a second launch.
            default:
                _charge = _top = _place = null;
                break;
        }
        return Stamp(word, now);
    }

    // Different signs can be sent within a single tick of the clock.
    private RageWord Stamp(DragonFeltWord word, double now) => new(_sent = Math.Max(now, Math.BitIncrement(_sent)), word);

    internal IEnumerable<RageWord> Joins(EntityId body, double left, double now)
    {
        if (_charge?.Body != body || left <= 0) yield break;
        if (_sky?.Body == body) yield return Stamp(_sky with { Seconds = 0 }, now);
        if (left > RageCourse.Back) yield return Stamp(_charge with { Seconds = (float)left }, now);
        if (_top is { } top)
        {
            var until = top.Phase == DragonPhase.Sign ? left - RageCourse.Top : left;
            if (until > 0) yield return Stamp(top with { Seconds = (float)until }, now);
        }
        if (_place is { } place) yield return Stamp(place with { Seconds = (float)left }, now);
    }
}

/// <summary>One screen. The sky is told independently of the dive and must never swallow its blow.</summary>
internal sealed class RageHeard
{
    private readonly MessageClock _clock = new();
    private double _sky, _charge, _course;

    internal DragonFeltWord? Read(RageWord word, double received, double roundTrip, double now)
    {
        var (sent, sign) = word;
        // The launch and the warning of the climb go out in the same step. Each carries information the other lacks.
        ref var last = ref (sign.What == DragonDoes.RedSky ? ref _sky : ref (sign.What == DragonDoes.Charges ? ref _charge : ref _course));
        if (!double.IsFinite(sent) || sent <= last || !RageWord.Times(sign.What) || !sign.Sound) return null;
        if (sign.Phase == DragonPhase.Over || sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now })
        {
            if (sent < Math.Max(_charge, _course)) return null;
            _charge = _course = sent;
        }
        last = sent;
        var age = _clock.Age(sent, received, roundTrip) + Math.Max(now - received, 0);
        if (sign.Phase == DragonPhase.Over || sign.Seconds <= 0) return sign;
        if (age >= sign.Seconds && sign.What != DragonDoes.RedSky) return null;
        return sign with { Seconds = (float)Math.Max(0, sign.Seconds - age) };
    }
}
