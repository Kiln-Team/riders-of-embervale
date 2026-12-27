// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// What the one on her back feels of her flight: from the moments of it (<see cref="OwnMoments"/>, the same the air and the sounds go by) to pushes through their view. How big they are is in
/// <see cref="OwnCamera"/>; here is when, and which share. Nothing of the game.
/// </summary>
internal sealed class OwnFeel
{
    /// <summary>A push begins so many seconds before her wings press hardest: then it is there with them.</summary>
    internal static readonly double Ahead = OwnCamera.Full.Beat.Rises;
    /// <summary>Her strokes are farther apart than this in all her clips. What comes sooner is the same one, in a clip that goes on where the last one was.</summary>
    internal const double Apart = 0.7;
    /// <summary>Degrees she leans to the side at which the view hangs outside as far as it does, and of which it takes no notice; and what of all that is nothing.</summary>
    internal const double BanksFull = 60, BanksFrom = 8, HangsLeast = 0.02;
    /// <summary>Degrees she falls below level from which on the view goes down after her, and at which it is all the way there: by the way she takes, not by her speed, or it would come only after seconds.</summary>
    internal const double FallsFrom = 15, FallsFull = 45;

    /// <summary>Up a steep way each stroke lifts them by so much more.</summary>
    internal const double ClimbsAdd = 0.35;
    /// <summary>The view hangs low behind her in a climb until she points so many degrees lower than they look, and not at all from the second number on; reckoned for when the hang is there, and that takes it a while.</summary>
    internal static readonly (double From, double None) ClimbsUntil = (2, 12);
    /// <summary>Speeds at which she throws herself back: from the first on one feels it, and at the second in full.</summary>
    internal static readonly (double From, double Full) Stops = (12, 32);
    /// <summary>
    /// How much the air knocks at her by speed: it does as she gets there, and she settles in it within so many seconds, so that nobody is shaken for minutes. Above that her view trembles by itself
    /// (<see cref="OwnCamera.Full"/>), for only a dive is faster. Close over the ground it knocks as long as she is there, so much.
    /// </summary>
    internal static readonly (double Speed, double Share)[] KnocksBySpeed = [(46, 0), (48, 0.15), (OwnNumbers.Boosts, 0.5), (60, 0.7)];
    internal const double KnocksSettle = 1.3, KnocksLow = 0.5, KnocksLeast = 0.05;
    /// <summary>One after the other, seconds apart and which way: nothing one could count along with.</summary>
    internal static readonly (double After, double Side, double Up)[] KnocksGo = [(0.31, 0.6, 0.8), (0.24, -1, 0.2), (0.38, 0.3, -0.9), (0.27, -0.5, 0.7), (0.35, 1, -0.3), (0.22, -0.2, -1)];

    /// <summary>
    /// Out of a dive the look is level at once, and her nose comes up a second later: from behind her one would see her belly just as her wings slam open. So the place of the view comes round with her nose, not with the
    /// look, which stays theirs: from so many degrees that she points lower than they look, a part of what is more, and all there is of it (<see cref="AirCamera.Over"/>) at the third number. It reckons with how fast
    /// they look up, so many seconds ahead, or it would always be late.
    /// </summary>
    internal const double StaysFrom = 6, StaysPart = 0.9, StaysFull = 25, StaysAhead = 0.3;
    /// <summary>It begins only out of a fall, at most so long after it, and ends as she points less than so much lower. Only then the view sinks under the pull-out, and at the latest after so many seconds.</summary>
    internal const double StaysAfter = 0.5, StaysUntil = 8, SinksMost = 1.5;

    /// <summary>
    /// Close over the ground the view hangs low behind her, and by itself it lets go of that only in a second or two. But her nose falls once she has braked, and their look may go up at any time: they would see her from below, her
    /// feet and the fan of her tail before everything. So there is only as much of it as leaves the view so many metres over the line of her back, and what is in it already is taken out as soon as it is too much
    /// (<see cref="AirCamera.Over"/>). All of it goes in so many seconds at the quickest.
    /// </summary>
    internal const double LowOver = 2, LowGoes = 0.4;
    private static readonly (double Speed, double Back)[] s_back = [.. OwnCamera.Full.BySpeed.Select(static v => (v.Speed, v.Back))];

    internal OwnMoments Moments { get; } = new();
    /// <summary>Degrees she points lower than they look, how fast that grows, and seconds since she fell.</summary>
    private double _lag, _grows, _fell = double.PositiveInfinity, _stays;
    private bool _over;
    /// <summary>A pull-out under which the view hasn't sunk yet, and since when.</summary>
    private (double Share, double For)? _sinks;
    private double _struck = Apart, _hangs, _settled, _knocks;
    private int _knock;
    /// <summary>Where it was told to hang, now and the time before, and how long ago; how much of the low one there may be; the seconds until the next word about it; and the pull-out it sinks under.</summary>
    private (double Low, double Climb) _hung, _hungBefore;
    private double _hungFor = double.PositiveInfinity, _room = 1, _lifts;
    private (double Share, double For) _opened;

    private readonly List<(AirPush Push, double Share)> _pushes = [];
    /// <summary>What goes through the view in this step.</summary>
    internal IReadOnlyList<(AirPush Push, double Share)> Pushes => _pushes;
    /// <summary>Where it hangs from now on. Null: in this step it isn't asked.</summary>
    internal AirHung? Hangs { get; private set; }
    /// <summary>The air knocks at her in this step: so much of a whole knock to the right and up.</summary>
    internal (double Side, double Up)? Knock { get; private set; }

    /// <summary>A step in the air.</summary>
    /// <param name="began">Her clip begins in it.</param>
    /// <param name="lag">Degrees she points lower than her rider looks.</param>
    internal void Step(double seconds, in OwnFlown now, bool began, double lag = 0)
    {
        Begins(seconds, now, began);
        if (Moments.Boost) _pushes.Add((AirPush.Boosts, 1));
        Stays(seconds, now.Path, lag);
        if (Moments.Opens > 0) _sinks = (Moments.Opens, 0);
        if (_sinks is var (opens, waits)) _sinks = _over && waits < SinksMost ? (opens, waits + seconds) : Sinks(opens);
        if (Moments.Tops > 0) _pushes.Add((AirPush.Tops, Moments.Tops));
        if (began && now.Clip is { Look: OwnLook.Brake } && Wings.Smooth((now.Speed - Stops.From) / (Stops.Full - Stops.From)) is > 0 and var stops) _pushes.Add((AirPush.Brakes, stops));
        // What is big goes first.
        if (!_over) Knocks(seconds, now.Speed);
        _opened = _pushes.Find(static p => p.Push == AirPush.Opens) is { Share: > 0 } pulls ? (pulls.Share, 0) : _opened with { For = _opened.For + seconds };
        Lifts(seconds, Room(now.Speed, lag));

        _hangs -= seconds;
        if (_hangs > seconds / 2) return;
        // On the beat and not a step late each time: only so do they add up to something steady.
        _hangs = Math.Max(0, _hangs + OwnCamera.HangsEvery);
        var bank = Math.Sign(now.Bank) * Wings.Smooth((Math.Abs(now.Bank) - BanksFrom) / (BanksFull - BanksFrom));
        // Her weight comes on: from there on it is the pull-out, and she draws away from them.
        var falls = now.Load > OwnNumbers.Loaded ? 0 : Wings.Smooth((-now.Path - FallsFrom) / (FallsFull - FallsFrom));
        // Out of speed her nose sinks while they still look up, and from low behind her they would see her belly: it lets go of the climb as she points lower than they look.
        var climbs = Moments.Climbs * (1 - Wings.Smooth((lag + OwnCamera.HangsEvery * Math.Max(0, _grows) - ClimbsUntil.From) / (ClimbsUntil.None - ClimbsUntil.From)));
        var low = Math.Min(Moments.Low, _room);
        (_hungBefore, _hung, _hungFor) = (_hung, (low, climbs), 0);
        if (new AirHung(bank, climbs, falls, low) is { Most: > HangsLeast } hangs) Hangs = hangs;
    }

    /// <summary>What was said last never got into their view, and what was in it is out again: they aim (<see cref="DragonShots"/>).</summary>
    internal void Unsaid() => (_hung, _hungBefore, _hungFor, _opened) = (default, default, double.PositiveInfinity, default);

    /// <summary>How much of the low hang there may be, 0 to 1, for the view to stay over the line of her back: it is behind her along the look, so it sinks towards that line as she points lower than they look.</summary>
    private double Room(double speed, double lag)
    {
        var over = DragonShots.Steers.Up - (DragonShots.Steers.Away + Wings.At(s_back, speed)) * Math.Sin(Math.Clamp(lag, -90, 90) * Math.PI / 180) - LowOver
            + OwnCamera.Full.Hangs.Climb.Up * There(_hung.Climb, _hungBefore.Climb, 0) + OwnCamera.Full.Opening.Up * _opened.Share * OwnCamera.Full.Opening.At(_opened.For);
        return Math.Clamp(over / -OwnCamera.Full.Hangs.Low, 0, 1);
    }

    /// <summary>What is in the view of something it was told last, and the time before, when a push that begins now is there.</summary>
    /// <param name="next">What it is told next.</param>
    private double There(double last, double before, double next)
    {
        var at = (_hungFor + OwnCamera.StaysEvery) / OwnCamera.HangsEvery;
        if (at >= 2) return 0;
        var goes = AirBurst.Smooth(at < 1 ? at : at - 1, 0, 1);
        return at < 1 ? before + (last - before) * goes : last + (next - last) * goes;
    }

    /// <summary>Takes out what is too much of the low hang.</summary>
    private void Lifts(double seconds, double room)
    {
        (_hungFor, _lifts) = (_hungFor + seconds, _lifts - seconds);
        _room = Math.Max(room, _room - seconds / LowGoes);
        if (_lifts > seconds / 2) return;
        _lifts = Math.Max(0, _lifts + OwnCamera.StaysEvery);
        var much = There(_hung.Low, _hungBefore.Low, Math.Min(Moments.Low, _room)) - _room;
        if (much > HangsLeast) _pushes.Add((AirPush.Stays, much * -OwnCamera.Full.Hangs.Low / OwnCamera.Full.Over.Up));
    }

    private (double, double)? Sinks(double share)
    {
        _pushes.Add((AirPush.Opens, share));
        return null;
    }

    private void Stays(double seconds, double path, double lag)
    {
        _grows += ((lag - _lag) / seconds - _grows) * (1 - Math.Exp(-seconds / 0.1));
        (_lag, _fell) = (lag, path < -FallsFrom ? 0 : _fell + seconds);
        _over = lag >= StaysUntil && (_over || _fell < StaysAfter);
        _stays = _over ? _stays - seconds : 0;
        if (!_over || _stays > seconds / 2) return;
        _stays = Math.Max(0, _stays + OwnCamera.StaysEvery);
        _pushes.Add((AirPush.Stays, Math.Clamp(StaysPart * (lag + StaysAhead * Math.Max(0, _grows) - StaysFrom) / StaysFull, 0, 1)));
    }

    private void Knocks(double seconds, double speed)
    {
        var share = Wings.At(KnocksBySpeed, speed);
        _settled += (share - _settled) * (1 - Math.Exp(-seconds / KnocksSettle));
        var knocks = Math.Max(share - _settled, KnocksLow * Moments.Low);
        _knocks -= seconds;
        if (_knocks > 0 || knocks < KnocksLeast) return;
        var (after, side, up) = KnocksGo[_knock++ % KnocksGo.Length];
        (_knocks, Knock) = (after, (side * knocks, up * knocks));
    }

    /// <summary>A step on her way down to the ground, on it, or up from it.</summary>
    /// <param name="leaves">Her feet leave it in this step, or (<paramref name="touches"/>) stand on it.</param>
    internal void Grounds(double seconds, in OwnFlown now, bool began, bool leaves, bool touches)
    {
        Begins(seconds, now, began);
        (_hangs, _settled, _lag, _grows, _fell, _over, _sinks) = (0, 0, 0, 0, double.PositiveInfinity, false, null);
        // Down there it hangs nowhere.
        Lifts(seconds, 0);
        if (leaves) _pushes.Add((AirPush.TakesOff, 1));
        if (touches) _pushes.Add((AirPush.Lands, 1));
    }

    private void Begins(double seconds, in OwnFlown now, bool began)
    {
        _pushes.Clear();
        (Hangs, Knock) = (null, null);
        Moments.Step(seconds, now);
        _struck += seconds;
        // The first stroke of a boost has a push of its own. What the clip has already gone past as it begins comes at once.
        if (now.Clip is not { Look: not OwnLook.Surge } clip || _struck < Apart || !clip.Strokes(now.At + Ahead, began ? Ahead + seconds : seconds)) return;
        _struck = 0;
        _pushes.Add((AirPush.Beats, clip.Hard * (1 + ClimbsAdd * Moments.Climbs)));
    }
}
