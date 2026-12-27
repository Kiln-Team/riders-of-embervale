// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// One rider's way up or down, as one screen draws it. The server moves a rider's place some 30 times a second, and the game draws exactly
/// that: a rider who jumps ten centimetres and then stands for a frame or three. Both ends know the way, though, so the screen goes along it
/// by a clock of its own, frame by frame, and the places that arrive only keep that clock right. It adds no delay, and places that come
/// late, or two at once, don't show.
/// </summary>
internal sealed class Glide(IPlaceWay way)
{
    /// <summary>Seconds in which most of a clock that is behind the server's is put right, and of one that is ahead of it. A place that comes
    /// early shows how late the clock is; one that comes late mostly shows that it was held up on its way.</summary>
    private const double CatchesUp = 0.3, FallsBack = 1.2;
    /// <summary>Seconds in which the clock takes to another speed, and most of a wrong place is put right.</summary>
    private const double SpeedSettles = 0.1, PlaceSettles = 0.07;
    /// <summary>Seconds the clock runs on without a new place, and seconds after which the server has stopped moving this rider halfway.</summary>
    private const double RunsOn = 0.2, Stopped = 0.35;
    /// <summary>Metres a place may be off the way (a turn of one radian counts as 0.3 m). Further than that it is no place of this way.</summary>
    private const double OffTheWay = 0.06;
    /// <summary>Seconds past the end of the way after which the server's place counts, whatever it is; and seconds past the end, or off the way,
    /// after which it is drawn as it is. A horse that leans into a turn at once has its rider elsewhere than where the way ends.</summary>
    private const double Waits = 0.25, Over = 0.7;
    private const double Reach = 0.35, Coarse = 0.02;

    private double _clock, _wrong, _speed, _seen, _still, _past, _astray, _frame, _at = double.NaN;
    private AttachmentOffset _place;
    private Vector3 _restPlace;
    private Quaternion _restTurn = Quaternion.Identity;
    private int _odd;
    private bool _started, _lost, _elsewhere;

    /// <summary>Where the rider was drawn last.</summary>
    internal AttachmentOffset Drawn { get; private set; }
    /// <summary>The rider is at the end of the way, and the server says the same: what it sends can be drawn as it is.</summary>
    internal bool Done { get; private set; }

    /// <summary>1 while they stand on the ground, 0 on the horse.</summary>
    internal double OnFoot => way.OnFoot(_clock);

    // For the line in the log.
    internal int Frames { get; private set; }
    internal double Began { get; private set; } = double.NaN;
    internal double LongestStep { get; private set; }
    internal double LongestSent { get; private set; }
    internal double LongestWait { get; private set; }
    internal double LongestFrame { get; private set; }
    internal double LastSeen => _at;

    /// <summary>One frame. <paramref name="sent"/>: the place the server has put the rider to; <paramref name="now"/>: seconds.</summary>
    internal AttachmentOffset Frame(in AttachmentOffset sent, double now)
    {
        if (!_started) return Start(sent, now);
        var passed = Math.Clamp(now - _at, 0, 0.25);
        _at = now;
        var step = Even(passed);
        LongestFrame = Math.Max(LongestFrame, passed);

        _still += passed;
        if (sent != _place)
        {
            LongestSent = Math.Max(LongestSent, Vector3.Distance(sent.Position, _place.Position));
            LongestWait = Math.Max(LongestWait, _still);
            (_place, _still) = (sent, 0);
            var (when, off) = Find(sent, _clock + step - Reach, _clock + step + Reach);
            if (off > OffTheWay) (when, off) = Find(sent, 0, way.Seconds);
            var wasLost = _lost;
            _lost = _elsewhere = off > OffTheWay;
            if (!_lost)
            {
                (_seen, _wrong) = (when, when - (_clock + step));
                if (wasLost)
                {
                    (_clock, _wrong, _speed) = (when, 0, 0);
                    Rest(way.At(when));
                }
            }
        }
        // Where the way stands still nothing new comes, and any time is as good as another.
        if (!_lost && Apart(way.At(_clock + step), sent) < 0.001) (_seen, _wrong) = (Math.Max(_seen, _clock + step), 0);
        else if (_still > Stopped) _lost = true;

        _past = _clock >= way.Seconds ? _past + step : 0;
        if (_past > Waits) _lost = true;
        _astray = _elsewhere ? _astray + step : 0;

        var before = Drawn;
        var fade = (float)Math.Exp(-step / PlaceSettles);
        if (_lost)
        {
            // Not on the way it said: after the server, softly.
            Drawn = new(Vector3.Lerp(sent.Position, before.Position, fade), Quaternion.Normalize(Quaternion.Slerp(sent.Orientation, before.Orientation, fade)));
            Rest(way.At(_clock));
        }
        else
        {
            _speed += (_wrong / (_wrong > 0 ? CatchesUp : FallsBack) - _speed) * (1 - Math.Exp(-step / SpeedSettles));
            var right = _speed * step;
            _wrong -= right;
            // The nearer the end of what is known, the slower.
            var ahead = Math.Clamp((_seen + RunsOn - _clock) / 0.05, 0, 1);
            _clock = Math.Min(way.Seconds, _clock + Math.Max(0, (step + right) * ahead));
            _restPlace *= fade;
            _restTurn = Quaternion.Slerp(Quaternion.Identity, _restTurn, fade);
            var on = way.At(_clock);
            Drawn = new(on.Position + _restPlace, Quaternion.Normalize(_restTurn * on.Orientation));
        }
        Frames++;
        LongestStep = Math.Max(LongestStep, Vector3.Distance(before.Position, Drawn.Position));
        Done = Apart(Drawn, sent) < 0.001 && (_past > Waits || Apart(sent, way.At(way.Seconds)) < 0.001) || _past > Over || _astray > Over;
        if (Done) Drawn = sent;
        return Drawn;
    }

    /// <summary>The moment in a frame at which this runs wavers. Frames themselves come evenly, or one is really late.</summary>
    private double Even(double passed)
    {
        if (Math.Abs(passed - _frame) < 0.35 * _frame)
        {
            _odd = 0;
            return _frame += (passed - _frame) * 0.1;
        }
        // One late frame says nothing of the next ones. A few alike do.
        if (_frame == 0 || ++_odd > 3) (_frame, _odd) = (passed, 0);
        return passed;
    }

    private AttachmentOffset Start(in AttachmentOffset sent, double now)
    {
        (_started, _place, _at, Began) = (true, sent, now, now);
        var (when, off) = Find(sent, 0, way.Seconds);
        _lost = off > OffTheWay;
        if (!_lost) _clock = _seen = Apart(way.At(0), sent) < 0.001 ? 0 : when;
        Drawn = sent;
        Rest(way.At(_clock));
        return sent;
    }

    /// <summary>Somebody who is drawn elsewhere already, on an earlier way, goes on from there.</summary>
    internal void GoesOnFrom(Glide earlier)
    {
        if (!earlier._started) return;
        (_started, _place, _at, Began, _frame) = (true, earlier._place, earlier._at, earlier._at, earlier._frame);
        Drawn = earlier.Drawn;
        _still = earlier._still;
        Rest(way.At(0));
    }

    private void Rest(AttachmentOffset on)
    {
        _restPlace = Drawn.Position - on.Position;
        _restTurn = Quaternion.Normalize(Drawn.Orientation * Quaternion.Inverse(on.Orientation));
        if (_restTurn.W < 0) _restTurn = Quaternion.Negate(_restTurn);
    }

    /// <summary>The time at which the way is nearest to a place, and how near.</summary>
    private (double When, double Off) Find(in AttachmentOffset sent, double from, double to)
    {
        (from, to) = (Math.Max(0, from), Math.Min(way.Seconds, to));
        var (best, least) = (from, double.MaxValue);
        for (var t = from; ; t = Math.Min(to, t + Coarse))
        {
            var off = Apart(way.At(t), sent);
            // Of places alike the one nearest to the clock.
            if (off < least - 1e-6 || off < least + 1e-6 && Math.Abs(t - _clock) < Math.Abs(best - _clock)) (best, least) = (t, off);
            if (t >= to) break;
        }
        var (low, high) = (Math.Max(from, best - Coarse), Math.Min(to, best + Coarse));
        for (var i = 0; i < 12; i++)
        {
            double a = low + (high - low) / 3, b = high - (high - low) / 3;
            if (Apart(way.At(a), sent) <= Apart(way.At(b), sent)) high = b;
            else low = a;
        }
        var middle = (low + high) / 2;
        var there = Apart(way.At(middle), sent);
        return there < least ? (middle, there) : (best, least);
    }

    private static double Apart(in AttachmentOffset a, in AttachmentOffset b)
    {
        var turned = 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(a.Orientation, b.Orientation))));
        // Acos of a number that is 1 but for its last digit is a tenth of a degree.
        return Vector3.Distance(a.Position, b.Position) + 0.3 * (turned < 0.002 ? 0 : turned);
    }
}
