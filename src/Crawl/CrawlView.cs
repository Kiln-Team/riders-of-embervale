// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the view of one that crawls has other than on level ground. Where it looks is the player's.</summary>
/// <param name="Distance">Metres from its middle to the camera.</param>
/// <param name="Within">Seconds in which it gets there. Kiln eases it by itself and the mouse feels nothing of it: it goes the way of what the speed adds.</param>
/// <param name="Down">Degrees the view is to look further down than the player does.</param>
/// <param name="Rate">Degrees a second it is turned there.</param>
/// <param name="Out">Metres its middle stands further off the rock than off level ground.</param>
/// <param name="Glides">Seconds in which the middle gets there.</param>
/// <param name="Close">How far its middle has gone to its rider's chest, 0 to 1: beside a camera that is near, what lies between the two would push them out of the picture.</param>
internal readonly record struct CrawlFrame(float Distance, float Within = 0, float Down = 0, float Rate = 0, float Out = 0, float Glides = 0, float Close = 0);

/// <summary>What the view hangs on in one step, on its feet and crawling.</summary>
/// <param name="Crawl">Null while it goes on its feet.</param>
/// <param name="Pace">Metres a second its reins give it ahead, on level ground.</param>
/// <param name="Yaw">Where the player's own view looks, degrees: Kiln turns only the picture.</param>
/// <param name="Pitch">Degrees down it looks.</param>
/// <param name="Menu">A menu fills their screen, for which the game may turn the view itself: it is all theirs then.</param>
internal readonly record struct CrawlSeen(double Seconds, Crawl? Crawl, WorldPosition Feet, Quaternion Attitude, double Pace, double Yaw = 0, double Pitch = 0, bool Menu = false);

/// <summary>What one player's game can do with an angle the view is to look further down than they do.</summary>
/// <param name="Most">Degrees it takes at most; 0: it can't turn the view at all.</param>
/// <param name="WhileLooking">It turns it while they move the mouse as well. Otherwise it waits until the mouse rests.</param>
internal readonly record struct ViewTurns(float Most, bool WhileLooking)
{
    internal bool Any => Most > 0;
}

/// <summary>
/// The ground's own view goes on over rock, with the same middle and the same mouse. Its rider stays in sight and about as large as ever. For that it looks from every place the animal comes to in the next two seconds, from flat to steep,
/// how far off a camera would have room there and see its rider, and finds the calmest way through all that. While the mouse rests the view comes down with the animal headfirst down a face, as slowly as it can, and goes back up to where the
/// player had it. While it moves the view is the player's as long as it is a good one; where the camera would have to stand in the rock it is led to the nearest good one, and the hand and that add up. And where there is less room the camera
/// glides nearer before, and out again after. Pure.
/// </summary>
/// <param name="can">How the player's game turns the view. If it can't, only the distance is seen to.</param>
internal sealed class CrawlView(CrawlNumbers how, CrawlAhead way, ViewTurns can)
{
    private readonly IRollingLand land = way.Land;
    private readonly bool turns = can.Any;
    /// <summary>What was found at a place of its way with one look: how far back there is room for the camera, how far back it sees its rider too (0: nowhere), and how far its rider is from it then.</summary>
    private record struct Found(long Key, int Turn, float Yaw, float Pitch, float Time, float Room, float Sight, float Off, WorldPosition Middle, WorldPosition Chest);

    /// <summary>The middle of the view and its rider's chest at such a place, and the animal itself on the ground it lies on there: its hips and its tail can come between the two, and nowhere may the camera be in it. Its feet stand as far to either side as Wide.</summary>
    private readonly record struct Place(WorldPosition Middle, WorldPosition Chest, WorldPosition Seat, WorldPosition Crown, WorldPosition Head, WorldPosition Neck, WorldPosition Breast, WorldPosition Hips, WorldPosition Root, WorldPosition Mid, WorldPosition Tip, WorldPosition Fore, WorldPosition Hind, Vector3 Wide);

    // How flat to how steep it looks: the steeper, the more a few degrees change. And one look more just as the view is. Ways lead through even steps of three degrees.
    private static readonly float[] Shares = [0, 0.19f, 0.36f, 0.51f, 0.64f, 0.75f, 0.85f, 0.93f, 1];
    private const int Most = 32, Looks = 9, AsIs = Looks, Steps = 25, More = 6;
    // Where its feet are as it climbs: beside its middle, and over the ground.
    private const float Spread = 1.05f, Foot = 0.15f;
    private const float Flat = 10, Headfirst = -0.4f;
    // The share of the hand's own moves that goes into paying back what is made up for (_owes).
    private const double Pays = 0.25;
    // What comes in so many seconds is looked at closely.
    private const float Soonish = 1.2f;
    // Degrees to those beside a view that is good.
    private const float Close = 14;
    // Metres its place may be off from what was thought and still be the same.
    private const float Same = 0.15f;
    // What is in the way of a look three and six degrees flatter counts so much for this one, and what is a place before or after.
    private const float Near = 0.8f, Nearer = 0.6f, Beside = 0.8f;
    private readonly Found[,] _found = new Found[Most, Looks + 1];
    private readonly (float S, float Speed, float Time, float Nose)[] _goes = new (float, float, float, float)[Most];
    private readonly float[] _costs = new float[Steps], _before = new float[Steps];
    private readonly sbyte[,] _from = new sbyte[Most + More, Steps];
    private readonly float[,] _bad = new float[Most + More, Steps];
    private readonly float[] _path = new float[Most];
    private double _gone, _yaw, _pitch, _turned, _lifted, _wait, _since, _free, _rests, _glides;
    private double _has, _speed, _point;
    // What the player pulled up against the lead stays in their own view after it. It is made up for in here, or they would look at the sky from the grass once the lead is gone.
    private double _owes;
    private int _known, _turn;
    private Vector3 _side;

    internal CrawlFrame Frame { get; private set; }

    /// <summary>Degrees the picture looks further down than the player does by now, as Kiln turns it.</summary>
    internal double Has => _has;

    /// <summary>Seconds for which the middle of the view is still on its way off the rock or back.</summary>
    internal double Glides => Math.Max(0, _glides);

    internal void Starts()
    {
        (_gone, _yaw, _turned, _lifted, _wait, _since, _free, _rests, _known, _side) = (0, double.NaN, 0, 0, 0, 0, 0, 9, 0, default);
        (_has, _speed, _point, _glides, _owes, _lost, _calm) = (0, 0, 0, 0, 0, 0, false);
        for (var i = 0; i < Most; i++) for (var k = 0; k <= Looks; k++) _found[i, k].Key = -1;
        Frame = new(how.View.Distance);
        Array.Fill(_round, float.MaxValue);
    }

    private float Pitch(int look) => Flat + (how.View.Down - Flat) * Shares[look];
    private float PitchAt(int step) => Flat + (how.View.Down - Flat) * step / (Steps - 1);

    /// <summary>One step. True when the view is another one from now on.</summary>
    internal bool Step(in CrawlSeen seen)
    {
        var dt = seen.Seconds;
        (_wait, _since, _glides) = (_wait - dt, _since + dt, _glides - dt);
        if (double.IsNaN(_yaw)) (_yaw, _pitch) = (seen.Yaw, seen.Pitch);
        var moved = Math.IEEERemainder(seen.Yaw - _yaw, 360);
        var takes = 1 - Math.Exp(-dt / Hears);
        _turned += (moved / Math.Max(dt, 1e-3) - _turned) * takes;
        _lifted += ((seen.Pitch - _pitch) / Math.Max(dt, 1e-3) - _lifted) * takes;
        Owes(seen.Pitch - _pitch);
        _rests = Math.Abs(moved) + Math.Abs(seen.Pitch - _pitch) > 0.1 ? 0 : _rests + dt;
        (_yaw, _pitch) = (seen.Yaw, seen.Pitch);
        Turns(dt);
        _gone += Math.Max(0, seen.Crawl?.Speed ?? seen.Pace) * dt;
        _lost = way.Knows || seen.Crawl is not null ? 0 : _lost + dt;
        if (_lost > Gone) return Leaves(seen);
        if (!way.Knows || seen.Crawl is { Airborne: true }) return false;
        // As long as nothing is in its way every other step will do.
        if (_steps++ % 2 != 0 && _calm) return false;
        Goes(seen);
        Fills(seen);
        Follows(_rests < how.View.RestsFor);
        if (_wait > 0 && !(_since > Soonest && !seen.Menu && Sweeps(Frame.Distance * 0.9f))) return false;
        _wait = how.View.Every;
        if (seen.Menu)
        {
            if (Frame.Down == 0) return false;
            Frame = Frame with { Down = 0, Glides = (float)Glides };
            return true;
        }
        if (_known == 0) return false;
        var plans = Plans(seen);
        _since = 0;
        return plans;
    }

    /// <summary>Seconds after which there is no way ahead of it any more: it swims.</summary>
    private const double Gone = 1;
    private double _lost;

    /// <summary>Without a way there is nothing the view would have to be near or turned for: it goes back to the plain one as it always does.</summary>
    private bool Leaves(in CrawlSeen seen)
    {
        var v = how.View;
        var down = turns && !seen.Menu ? Math.Clamp((float)_owes, 0, can.Most) : 0;
        if (_wait > 0 || Frame.Distance == v.Distance && Frame.Out == 0 && Math.Abs(Frame.Down - down) < 2) return false;
        var next = Math.Min(v.Distance, Frame.Distance + Math.Max(v.Leaves.Least, Frame.Distance * v.Leaves.Share) * (float)Math.Min(_since, 2 * v.Every));
        var close = v.Close(next);
        if (Frame.Out != 0) _glides = v.Out.In;
        else if (close != Frame.Close) _glides = v.Within;
        Frame = new(next, close != Frame.Close ? AtOnce : v.Within, down, turns ? v.Turns : 0, 0, (float)Glides, close);
        (_wait, _since) = (v.Every, 0);
        return true;
    }

    /// <summary>In so many seconds a pull of the hand is known for what it is.</summary>
    private const double Hears = 0.05;
    /// <summary>Seconds between two requests when the hand sweeps the camera towards rock. They run out if it is so all the time, and it never is.</summary>
    private const double Soonest = 0.06;
    /// <summary>Looks ahead along the hand, and seconds between them.</summary>
    private const int Soon = 5;
    private const float Apart = 0.1f;
    private readonly float[] _soon = new float[Soon];
    /// <summary>A hand begins to pull before anybody can know it: how much room there is a little beside the view. One look at a time.</summary>
    private static readonly (float Yaw, float Pitch)[] Round = [(-13, 0), (13, 0), (0, -12), (-26, -4), (26, -4)];
    private readonly float[] _round = new float[Round.Length];
    private int _looks, _steps;
    private bool _calm;

    /// <summary>As the hand goes the camera will soon be in rock, or have some between it and its rider, unless it is nearer than that. Kiln would bring it out of there from one picture to the next, all the way.</summary>
    private bool Sweeps(float than)
    {
        foreach (var room in _soon) if (room < than) return true;
        return false;
    }

    /// <summary>How much room there will be where the hand turns the view, if it goes on like that, as the animal goes on under it.</summary>
    private void Follows(bool hand)
    {
        var v = how.View;
        Array.Fill(_soon, float.MaxValue);
        if (_known == 0) return;
        var n = _looks++ % Round.Length;
        var near = _goes[Math.Min(1, _known - 1)];
        _round[n] = Math.Max(v.Careful.Least, Free(near.S, near.Speed, Round[n].Yaw, Round[n].Pitch, v.Least) * v.Careful.Share);
        if (!hand) return;
        var (turned, lifted) = (Math.Clamp(_turned, -140, 140), Math.Clamp(_lifted + _speed, -90, 90));
        var at = 0;
        for (n = 0; n < Soon; n++)
        {
            var time = (n + 1) * Apart;
            while (at < _known - 1 && _goes[at].Time < time) at++;
            var (b, a) = (_goes[at], at > 0 ? _goes[at - 1] : (S: 0f, Speed: _goes[0].Speed, Time: 0f, Nose: 0f));
            var s = a.S + (b.S - a.S) * Math.Clamp((time - a.Time) / Math.Max(0.01f, b.Time - a.Time), 0, 1);
            var goes = v.Hand.Late + Math.Min(v.Hand.Goes, time);
            _soon[n] = Free(s, b.Speed, turned * goes, lifted * goes, v.Least);
        }
    }

    /// <summary>Metres free of rock before and behind its rider at such a place, with a view turned so far from the one there is.</summary>
    private float Free(float s, float speed, double yaw, double pitch, float least)
    {
        var (room, sight, _) = Sees(At(s, speed), _yaw + yaw, Math.Clamp(_pitch + _has + pitch, -80, 85), how.View.Hand.Ball, least);
        return Math.Max(least, sight > 0 ? sight : room);
    }

    /// <summary>Where the player has the view, without what they pulled against the lead.</summary>
    private double Own(in CrawlSeen seen) => seen.Pitch + _owes;

    /// <summary>What is made up for goes away again under the hand's own moves, where nobody feels it.</summary>
    private void Owes(double moved)
    {
        if (!turns) return;
        if (Math.Abs(_point - _owes) > 3) _owes = Math.Max(_owes, Flat - _pitch - moved);
        else _owes = Math.Max(0, _owes - Math.Abs(moved) * Pays);
    }

    /// <summary>How Kiln turns the picture: a point runs to what was asked for as fast as that was allowed, and the picture follows it on a soft spring, whatever the player does with the mouse.</summary>
    private void Turns(double dt)
    {
        if (!turns) return;
        // One that can't do both stands still as long as the hand moves the view, and a moment longer.
        if (!can.WhileLooking && _rests < how.View.RestsFor)
        {
            (_point, _speed) = (_has, 0);
            return;
        }
        var most = Math.Max(Frame.Rate, how.View.Turns) * dt;
        var point = _point + Math.Clamp(Frame.Down - _point, -most, most);
        var (rate, w) = ((point - _point) / dt, Spring);
        var (off, more) = (_has - _point + 2 * rate / w, _speed - rate);
        var (b, left) = (more + w * off, Math.Exp(-w * dt));
        (_has, _speed) = (point - 2 * rate / w + (off + b * dt) * left, rate + (b - w * (off + b * dt)) * left);
        _point = point;
    }

    /// <summary>Its stiffness (kTurnSeconds in Kiln's turn.h), so the picture is so many seconds behind that point.</summary>
    private const double Spring = 4.744 / 0.8, Late = 2 / Spring;

    private long Key(int i) => (long)Math.Ceiling(_gone / how.View.Places) + i;
    private int Slot(int i) => (int)(Key(i) % Most);

    /// <summary>When it will be where, and how fast.</summary>
    private void Goes(in CrawlSeen seen)
    {
        var v = how.View;
        // Turned to another way: what was found there is for another one, and only good until it has looked again. Going straight on over an edge or a foot its side stays its side.
        var side = Vector3.Transform(Vector3.UnitX, seen.Attitude);
        if (Vector3.Dot(side, _side) < 0.98f)
        {
            _side = side;
            _turn++;
        }
        var (at, time) = (0f, 0f);
        var speed = (float)Math.Max(0, seen.Crawl?.Speed ?? seen.Pace);
        var up = Vector3.Transform(Vector3.UnitY, seen.Attitude);
        for (_known = 0; _known < Most; _known++)
        {
            var s = (float)(Key(_known) * v.Places - _gone);
            if (s > way.Far - how.Body.Fore - 0.3f || time > v.Sees) return;
            var steep = Math.Clamp((Math.Acos(Math.Clamp(up.Y, -1, 1)) * 180 / Math.PI - how.Grips.From) / (how.Grips.Full - how.Grips.From), 0, 1);
            var pace = (float)Math.Min(Math.Clamp(seen.Pace, 0, 12) * (1 + (how.Slower(seen.Pace) - 1) * steep), s < way.Drop ? way.Most(s) : double.MaxValue);
            var takes = (s - at) / Math.Max(1, (speed + pace) / 2);
            speed = Math.Min(pace, speed + 5 * takes);
            (at, time) = (s, time + takes);
            (_, var ahead, up) = way.At(s);
            _goes[_known] = (s, speed, time, ahead.Y);
        }
    }

    /// <summary>Looks from a few places at a time: the nearest that nobody has looked from yet with such a view, first with the view as it is, then with all it can have become by then.</summary>
    private void Fills(in CrawlSeen seen)
    {
        var v = how.View;
        var (yaw, turned) = ((float)seen.Yaw, (float)Math.Clamp(_turned, -140, 140));
        var (left, asIs) = (v.Looks, (float)Math.Min(seen.Pitch + _has, 85));
        var (at, place) = (-1, default(Place));
        var hand = _rests < v.RestsFor;
        for (var i = 0; i < _known && left > 0 && !hand; i++) if (Worth(i) && Old(i, AsIs, asIs)) Looks1(i, AsIs, asIs);
        yaw = (float)seen.Yaw + turned * 0.25f;
        if (!turns) return;
        var from = Math.Clamp(asIs, Flat, v.Down);
        _calm = Calm(from, hand);
        // Every other look first, and what lies between them only for what comes soon, a few in each step.
        for (var first = 1; first >= 0; first--)
        {
            var least = first * left * 2 / 3;
            for (var i = 0; i < _known && left > least && (first == 0 || _goes[i].Time < Soonish); i++)
            {
                if (!Worth(i)) continue;
                var reach = _calm ? Close : (hand ? v.Hurries : v.Turns) * _goes[i].Time + 18;
                for (var k = first; k < Looks && left > least; k += 2)
                    if (Math.Abs(Pitch(k) - from) <= reach && Old(i, k, Pitch(k))) Looks1(i, k, Pitch(k));
            }
        }

        // Far off every other place will do: it looks from the others once it is nearer.
        bool Worth(int i) => _goes[i].Time < Soonish || Key(i) % 2 == 0;

        bool Old(int i, int k, float pitch)
        {
            ref var f = ref _found[Slot(i), k];
            if (f.Key != Key(i) || Math.Abs(Math.IEEERemainder(f.Yaw - yaw, 360)) > 7 + 0.08f * Math.Abs(turned) || Math.Abs(f.Pitch - pitch) > 4) return true;
            if (f.Turn == _turn && f.Time <= _goes[i].Time + 1.2f) return false;
            // It has turned, or knows its way there better by now. As long as it will lie there as was thought nothing else is to be seen.
            Lies(i);
            if (WallSense.Delta(place.Middle, f.Middle).LengthSquared() > Same * Same || WallSense.Delta(place.Chest, f.Chest).LengthSquared() > Same * Same) return true;
            (f.Turn, f.Time) = (_turn, _goes[i].Time);
            return false;
        }

        void Lies(int i)
        {
            if (at != i) (at, place) = (i, At(i));
        }

        void Looks1(int i, int k, float pitch)
        {
            left--;
            Lies(i);
            var (room, sight, off) = Sees(place, yaw, pitch, v.Ball, v.Least);
            _found[Slot(i), k] = new(Key(i), _turn, yaw, pitch, _goes[i].Time, room, sight, off, place.Middle, place.Chest);
        }
    }

    /// <summary>The view is the player's own and stays good as it is, wherever it goes: then no other is looked for, only those close by.</summary>
    private bool Calm(float pitch, bool hand)
    {
        if (Frame.Down != 0 || Math.Abs(_point) > 0.5 || _owes > 0.5) return false;
        for (var i = 0; i < _known; i++)
            for (var flatter = 0; flatter <= 6; flatter += 3)
                if (Costs(i, Math.Max(Flat, pitch - flatter), hand) > 0) return false;
        return true;
    }

    private Place At(int i) => At(_goes[i].S, _goes[i].Speed);

    private Place At(float s, float speed)
    {
        var (v, body) = (how.View, how.Body);
        var (at, ahead, up) = way.At(s);
        var lag = way.At(Math.Max(0, s - 0.5f)).Ahead * (float)Math.Min(v.LagsMost, speed * v.Lags);
        // Where it goes down headfirst its tail is out of the way (CrawlBody.Falls).
        var root = Back(body.Tail[0]);
        var aside = way.Falls(s) > 0;
        var chest = WallSense.Add(at, up * v.Rider.Y + ahead * v.Rider.X);
        var middle = WallSense.Add(at, up * (v.OffRock + v.Out.Metres * Steep(up)) - ahead * v.Behind + Vector3.UnitY * v.High - lag);
        // At the foot of a face it would be in the ground: Kiln keeps it out.
        var to = WallSense.Delta(middle, chest);
        var hit = land.Roll(chest, to, 0);
        if (hit is { Known: true, Hit: true, Inside: false }) middle = WallSense.Add(chest, to * Math.Max(0, 1 - (to.Length() - hit.Metres + v.Ball) / to.Length()));
        return new(middle, chest, WallSense.Add(chest, up * -0.5f), WallSense.Add(chest, up * 0.5f), Back(body.Head), Back(body.Neck), Back(new(body.Chest, body.Spine)), Back(new(body.Loins, body.Spine)), root, aside ? root : Back(body.Tail[body.Tail.Count / 2]), aside ? root : Back(body.Tail[^1]), Back(new(body.Fore, Foot)), Back(new(body.Hind, Foot)), Vector3.Cross(up, ahead) * Spread);

        WorldPosition Back(Vector2 part)
        {
            var (on, over) = way.On(s + part.X);
            return WallSense.Add(on, over * part.Y);
        }
    }

    /// <summary>How much of a face it is: there the middle of the view stands further off.</summary>
    private static float Steep(Vector3 up) => Math.Clamp((0.75f - up.Y) / 0.4f, 0, 1);

    private bool Plans(in CrawlSeen seen)
    {
        var v = how.View;
        var hand = _rests < v.RestsFor;
        var (down, rate) = turns ? Finds(seen, hand) : (0, 0);
        // The picture gets to where the point is now only after that while.
        var drawn = (float)(seen.Pitch + _has);
        for (var i = 0; i < _known; i++)
        {
            if (!turns) _path[i] = drawn;
            else if (_goes[i].Time < Late) _path[i] = drawn + (_path[i] - drawn) * (float)(_goes[i].Time / Late);
        }
        // How near it has to be by then, and so already now: it comes nearer no faster than the eye likes it.
        var (most, hidden, since) = (v.Distance, 0f, 0f);
        // The place that asks for that, and when it comes.
        var (ends, by) = (v.Distance, 0f);
        // Where the hand sweeps the camera into rock Kiln would bring it nearer all at once: sooner and faster is softer than that.
        var comes = hand ? v.Hand.Comes : v.Comes;
        var sooner = hand ? v.Hand.Within + 0.1f : v.Sooner;
        // The hand is quicker than the lead: while it turns the view what comes next is where it goes, and nobody knows what comes after that.
        for (var n = 0; n < Soon && hand; n++) Must(_soon[n], (n + 1) * Apart);
        foreach (var room in _round) Must(room, 0);
        for (var i = 0; i < _known && !hand; i++)
        {
            if (Through(i, _path[i], Math.Abs(_path[i] - drawn) < 3) is not { } f) continue;
            var time = _goes[i].Time;
            // What passes between the two for a moment only is no reason to come nearer.
            if (f.Sight > f.Room - 0.3f || f.Sight <= 0) hidden = 0;
            else hidden += i > 0 ? time - since : time;
            since = time;
            Must(Math.Max(v.Least, hidden > 0.2f ? f.Sight : f.Room), time);
        }
        // What Kiln holds already goes back out no faster than anything else.
        var was = Math.Min(Frame.Distance, Now(seen));
        _free = most > was + 0.3f ? _free + _since : 0;
        var next = most < was - 0.1f ? Math.Max(most, was * (float)Math.Exp(-(hand ? v.Hand.Most : comes) * _since)) : _free > v.Waits ? Math.Min(most, was + Math.Max(v.Leaves.Least, was * v.Leaves.Share) * (float)_since) : was;
        if (v.Distance - next < 0.15f) next = v.Distance;
        var lies = Lies(seen);
        var stands = lies ? Out() : Frame.Out;
        var sweeps = next < Frame.Distance && Sweeps(Frame.Distance * 0.9f);
        // Near its rider the middle goes to their chest as the camera comes: the two in one go, all the way to where it has to be, and as slowly as there is time for.
        var (close, takes) = (v.Close(next), 0f);
        if (close > 0 || Frame.Close > 0)
        {
            if (next < was)
            {
                next = hand ? Math.Min(next, most) : Math.Min(next, ends);
                // A glide begins slowly. What is there in a moment can't wait for that.
                var soon = !hand && by < v.Within;
                takes = Math.Max(sweeps || soon ? v.Hand.Within : Math.Clamp(by - 0.1f, v.Within, 1.2f), (float)Math.Log(was / next) / (soon ? 1.6f * v.Hand.Most : v.Hand.Most));
            }
            else if (next > was)
            {
                // Kiln glides from where the view was, and that doesn't swing along with its body: while it swings only a short way at a time.
                next = lies ? most : Math.Min(most, was * 1.5f);
                takes = lies ? Math.Clamp((next - was) / Math.Max(v.Leaves.Least, was * v.Leaves.Share) * 0.7f, v.Within, v.Out.In) : v.Within;
            }
            if (Math.Abs(next - Frame.Distance) < 0.2f) next = Frame.Distance;
            close = v.Close(next);
        }
        if (close != Frame.Close) _glides = Math.Max(takes, stands == Frame.Out ? 0 : _glides);
        else if (stands == Frame.Out)
        {
            if (Math.Abs(next - Frame.Distance) < 0.02f && down == Frame.Down && rate == Frame.Rate) return false;
            // On its way there it would have to start anew for that.
            if (_glides > 0.1 && next > Frame.Distance * 0.9f && Math.Abs(down - Frame.Down) < 8) return false;
        }
        else _glides = v.Out.In;
        Frame = new(next, close != Frame.Close ? AtOnce : sweeps ? v.Hand.Within : v.Within, down, rate, stands, (float)Math.Max(0, _glides), close);
        return true;

        void Must(float far, float time)
        {
            var now = far * (float)Math.Exp(comes * Math.Max(0, time - sooner));
            if (now < most) (most, ends, by) = (now, far, time);
        }
    }

    /// <summary>Seconds for the distance where the middle glides and takes the camera along.</summary>
    private const float AtOnce = 0.05f;

    /// <summary>The middle of the view with the camera so far from it.</summary>
    private WorldPosition Middle(in Place place, float share) => WallSense.Add(place.Middle, (WallSense.Delta(place.Chest, place.Middle) + WallSense.Delta(place.Crown, place.Seat) * how.View.Closes.Over) * share);

    /// <summary>How far off the rock the middle of the view has to be: on a face, a little before it is there, and not where rock hangs over it.</summary>
    private float Out()
    {
        var v = how.View;
        for (var i = 0; i < _known && (i == 0 || _goes[i].Time < v.Out.Sees); i++)
        {
            var (at, _, up) = way.At(_goes[i].S);
            if (Steep(up) < (Frame.Out > 0 ? 0.3f : 0.7f)) continue;
            return land.Roll(WallSense.Add(at, up * v.Rider.Y), up * (v.OffRock + v.Out.Metres + 0.4f - v.Rider.Y), 0) is { Known: true, Hit: false } ? v.Out.Metres : 0;
        }
        return 0;
    }

    /// <summary>Its body lies still and goes on doing so for a moment. While it swings over an edge the middle of the view doesn't move out or back: Kiln glides from where the view was, and that wouldn't swing along.</summary>
    private bool Lies(in CrawlSeen seen)
    {
        const double Still = 0.5;
        if (seen.Crawl is { Spin: > Still }) return false;
        var up = Vector3.Transform(Vector3.UnitY, seen.Attitude);
        for (var i = 0; i < _known && _goes[i].Time < how.View.Out.In * 0.6f; i++) if (Vector3.Dot(way.At(_goes[i].S).Up, up) < 0.92f) return false;
        return true;
    }

    /// <summary>What was found at a place for a look between two that were felt.</summary>
    private Found? Through(int i, float pitch, bool asIs)
    {
        var slot = Slot(i);
        if (asIs) return _found[slot, AsIs] is var f && f.Key == Key(i) ? f : null;
        var at = Math.Clamp((pitch - Flat) / (how.View.Down - Flat), 0, 1);
        var over = 0;
        while (Shares[over] < at) over++;
        var under = over > 0 && Shares[over] > at ? over - 1 : over;
        while (under > 0 && _found[slot, under].Key != Key(i)) under--;
        while (over < Looks - 1 && _found[slot, over].Key != Key(i)) over++;
        var (a, b) = (_found[slot, under], _found[slot, over]);
        if (a.Key != Key(i)) return b.Key == Key(i) ? b : null;
        if (b.Key != Key(i) || under == over) return a;
        var t = (at - Shares[under]) / (Shares[over] - Shares[under]);
        // The room grows as one over the look's angle to the rock, not evenly. And where one of the two doesn't see its rider, nobody knows how far that goes.
        return a with { Room = Mean(a.Room, b.Room), Sight = a.Sight <= 0 || b.Sight <= 0 ? 0 : Mean(a.Sight, b.Sight), Off = a.Off <= 0 || b.Off <= 0 ? 0 : Mean(a.Off, b.Off) };

        float Mean(float x, float y) => x * y / Math.Max(0.1f, y + (x - y) * t);
    }

    /// <summary>What a second of such a view costs: its rider hidden, or too large. While the hand moves a view is good as soon as it has room enough.</summary>
    private float Costs(int i, float pitch, bool hand)
    {
        // Where nobody has looked yet it is taken to be as at the nearest place before, or after.
        Found? found = null;
        for (var n = i; n >= 0 && found is null; n--) found = Through(n, pitch, false);
        for (var n = i + 1; n < _known && found is null; n++) found = Through(n, pitch, false);
        if (found is not { } f) return 0;
        // Its own back between the two passes by; what brings the camera near and lets it go again is what the eye minds most.
        var near = f.Off > 0 ? f.Off : f.Sight > 0 ? f.Sight : f.Room;
        var (view, costs) = (how.View, how.View.Costs);
        return (f.Sight <= 0 ? costs.Hidden : f.Off <= 0 ? costs.Passes : 0) + Math.Max(0, (hand ? view.Good : view.Enough) - near) / view.Enough * costs.Near;
    }

    /// <summary>The calmest way of the look through all places. How much further down than the player's own it is to look now, and how fast it gets there.</summary>
    private (float Down, float Rate) Finds(in CrawlSeen seen, bool hand)
    {
        var v = how.View;
        for (var i = 0; i < _known + More; i++) for (var n = 0; n < Steps; n++) _bad[i, n] = i < _known ? Costs(i, PitchAt(n), hand) : _bad[_known - 1, n];
        var shown = (float)Math.Clamp(seen.Pitch + _point, Flat, v.Down);
        // A good view is left alone while the hand moves it. On level ground it goes back to where the player has it all the same.
        var own = hand && !Level() ? shown : (float)Math.Clamp(Own(seen), Flat, v.Down);
        var bad = Leads(shown, own, v.Turns);
        // The hand has turned it to where there is no room, faster than the calm way gets it out of there.
        var rate = v.Turns;
        if (bad > v.Urgent && bad - Leads(shown, own, v.Hurries) > v.Urgent / 2) rate = v.Hurries;
        else Leads(shown, own, v.Turns);
        return (Next(seen, shown, own, rate), rate);
    }

    /// <summary>The ground under its head and its feet is level, and there it goes on for a moment.</summary>
    private bool Level()
    {
        for (var i = 0; i < _known && (i == 0 || _goes[i].Time < 0.6f); i++) if (way.On(_goes[i].S + how.Body.Fore).Up.Y < 0.8f) return false;
        return true;
    }

    /// <summary>Finds that way, turning no faster than so. What is still bad on it in the next moments.</summary>
    private float Leads(float begins, float own, float rate)
    {
        var v = how.View;
        var wide = (v.Down - Flat) / (Steps - 1);
        var start = (int)Math.Round((begins - Flat) / wide);
        Array.Fill(_before, float.MaxValue);
        _before[start] = 0;
        var time = 0f;
        var went = 0;
        // What comes after the last place it knows is taken to be like that one: else it wouldn't start for what it can't reach before.
        for (var i = 0; i < _known + More; i++)
        {
            var takes = i < _known ? Math.Max(0.02f, _goes[i].Time - time) : 0.3f;
            time += takes;
            // The picture comes a little after the point that runs ahead of it.
            var all = (int)(rate * 0.9f * Math.Max(0, time - Late) / wide + 0.5f);
            var reach = all - went;
            went = all;
            for (var n = 0; n < Steps; n++)
            {
                (_costs[n], _from[i, n]) = (float.MaxValue, 0);
                if (Math.Abs(n - start) > all) continue;
                for (var d = -reach; d <= reach; d++)
                {
                    if (n + d < 0 || n + d >= Steps || _before[n + d] == float.MaxValue) continue;
                    var cost = _before[n + d] + Math.Abs(d) * wide * v.Costs.Turned;
                    if (cost < _costs[n]) (_costs[n], _from[i, n]) = (cost, (sbyte)d);
                }
                if (_costs[n] == float.MaxValue) continue;
                _costs[n] += takes * (Bad(i, n) + Math.Abs(PitchAt(n) - own) * v.Costs.Own);
            }
            _costs.CopyTo(_before, 0);
        }
        var best = 0;
        for (var n = 1; n < Steps; n++) if (_before[n] < _before[best]) best = n;
        var bad = 0f;
        for (var i = _known + More - 1; i >= 0; i--)
        {
            if (i < _known)
            {
                _path[i] = PitchAt(best);
                if (_goes[i].Time < v.Hand.Falls) bad += Bad(i, best) * (_goes[i].Time - (i > 0 ? _goes[i - 1].Time : 0));
            }
            best += _from[i, best];
        }
        return bad;

        // It may be there a little sooner or later than thought, and what is in the way if it looks a little flatter is close.
        float Bad(int i, int n)
        {
            var bad = _bad[i, n];
            if (i > 0) bad = Math.Max(bad, _bad[i - 1, n] * Beside);
            if (i + 1 < _known + More) bad = Math.Max(bad, _bad[i + 1, n] * Beside);
            if (n > 0) bad = Math.Max(bad, _bad[i, n - 1] * Near);
            if (n > 1) bad = Math.Max(bad, _bad[i, n - 2] * Nearer);
            return bad;
        }
    }

    /// <summary>What to ask for now, so that the view goes that way.</summary>
    private float Next(in CrawlSeen seen, float begins, float own, float rate)
    {
        var v = how.View;
        var wide = (v.Down - Flat) / (Steps - 1);
        // As far as it goes the same way from here on; it stays while it could still wait, but once under way it doesn't stop for a moment only.
        var (to, side, going, now) = (begins, 0, Math.Abs(Frame.Down - _point) < 1 ? 0 : Math.Sign(Frame.Down - _point), false);
        for (var i = 0; i < _known; i++)
        {
            var on = _path[i] - to;
            if (Math.Abs(on) < wide * 0.6f) continue;
            if (side != 0 && Math.Sign(on) != side) break;
            (to, side) = (_path[i], Math.Sign(on));
            now |= side == going || side == Math.Sign(own - begins) || Math.Abs(to - begins) > rate * 0.9f * (_goes[i].Time - Late - v.Early);
        }
        if (!now) to = begins;
        // Back to where the player has it there is no hurry: just as the way goes.
        else if (side == Math.Sign(own - begins))
        {
            var (at, when) = (1, (float)(Late + v.Every));
            while (at < _known - 1 && _goes[at].Time < when) at++;
            to = at < _known ? _path[at - 1] + (_path[at] - _path[at - 1]) * Math.Clamp((when - _goes[at - 1].Time) / Math.Max(0.01f, _goes[at].Time - _goes[at - 1].Time), 0, 1) : _path[0];
            // Never the other way round.
            if (side * (to - begins) < 0) to = begins;
        }
        // Where it is now it stays, however far up or down the player looks beyond what is reckoned with here.
        var down = to == begins ? (float)_point : Math.Abs(to - Math.Clamp(Own(seen), Flat, v.Down)) < 3 ? (float)_owes : (float)(to - seen.Pitch);
        down = Math.Clamp(down, -can.Most, can.Most);
        // A little more or less is not worth a word.
        return Math.Abs(down - Frame.Down) < 2 && down != 0 ? Frame.Down : down;
    }

    /// <summary>The room there is right now: where the hand turned the view so that rock is behind it, Kiln holds the camera nearer already.</summary>
    private float Now(in CrawlSeen seen) =>
        Math.Max(how.View.Least, Room(Middle(At(0, (float)Math.Max(0, seen.Crawl?.Speed ?? seen.Pace)), Frame.Close), Look(seen.Yaw, seen.Pitch + _has), seen.Yaw, how.View.Closer.Ball, 0) ?? how.View.Distance);

    private static Vector3 Look(double yaw, double pitch)
    {
        var ((sin, cos), (down, level)) = (Math.SinCos(yaw * Math.PI / 180), Math.SinCos(pitch * Math.PI / 180));
        return new((float)(sin * level), (float)-down, (float)(cos * level));
    }

    /// <summary>How far from the middle of the view the camera can be with such a look: rock is not behind it; and how far so that neither rock nor the animal is between it and its rider.</summary>
    private (float Room, float Sight, float Off) Sees(in Place place, double yaw, double pitch, float ball, float least)
    {
        var v = how.View;
        var look = Look(yaw, pitch);
        var room = Bare(place, place.Middle, look, Math.Max(least, Room(place.Middle, look, yaw, ball, ball * 0.5f) ?? v.Distance));
        // So near its middle is not there but nearer its rider, and what is behind that may be nearer still.
        if (v.Close(room) is > 0 and var share && Middle(place, share) is var middle) room = Math.Min(room, Bare(place, middle, look, Math.Max(least, Room(middle, look, yaw, ball, ball * 0.5f) ?? v.Distance)));
        for (var far = room; ; far = Math.Max(least, far * 0.8f))
        {
            var to = WallSense.Delta(WallSense.Add(Middle(place, v.Close(far)), look * -far), place.Chest);
            if (land.Roll(place.Chest, to, 0) is not { Hit: true } and not { Inside: true })
            {
                // Its own back before its rider or its rider at the edge of the picture: no reason to come nearer.
                var length = to.Length();
                var rises = Math.Asin(Math.Clamp(to.Y / length, -1, 1)) * 180 / Math.PI - pitch;
                return (room, far, Math.Abs(rises) < v.Middle && Clear(place, to) ? length : 0);
            }
            if (far <= least) return (room, 0, 0);
        }
    }

    /// <summary>How far back from there the camera has room, felt with four lines as far apart as it is big: a ball costs twenty times as much. Null: nobody knows.</summary>
    private float? Room(WorldPosition middle, Vector3 look, double yaw, float ball, float spare)
    {
        var v = how.View;
        var (sin, cos) = Math.SinCos(yaw * Math.PI / 180);
        var right = new Vector3((float)cos, 0, (float)-sin);
        var over = Vector3.Cross(look, right);
        // Farther than the nearest rock found so far none of them has to look.
        var least = v.Distance;
        for (var i = 0; i < 4; i++)
        {
            var off = i switch { 0 => default, 1 => right * 0.8f + over * 0.6f, 2 => right * -0.8f + over * 0.6f, _ => -over } * ball;
            var room = land.Roll(WallSense.Add(middle, off), look * -(least + spare), 0);
            if (!room.Known) return null;
            if (room.Inside && i == 0) return 0;
            if (room is { Hit: true, Inside: false }) least = Math.Min(least, room.Metres - spare);
        }
        return least;
    }

    /// <summary>The same, and not in the animal or its rider: with rock right behind it there is no other place left than before them.</summary>
    private static float Bare(in Place place, WorldPosition middle, Vector3 look, float room)
    {
        const float air = 0.38f, near = 0.4f;
        var (seat, crown, head, neck, breast) = (From(place.Seat), From(place.Crown), From(place.Head), From(place.Neck), From(place.Breast));
        var (hips, root, mid, tip) = (From(place.Hips), From(place.Root), From(place.Mid), From(place.Tip));
        var (fore, hind, wide) = (From(place.Fore), From(place.Hind), place.Wide);
        for (; room > near; room -= 0.15f)
        {
            var eye = look * -room;
            if (!In(seat, crown, 0.3f, 0.2f) && !In(head, neck, 0.25f, 0.35f) && !In(neck, breast, 0.35f, 0.36f) && !In(breast, hips, 0.36f, 0.36f) && !In(hips, root, 0.36f, 0.32f) && !In(root, mid, 0.32f, 0.27f) && !In(mid, tip, 0.27f, 0.12f)
                && !In(breast, fore + wide, 0.3f, 0.2f) && !In(breast, fore - wide, 0.3f, 0.2f) && !In(hips, hind + wide, 0.3f, 0.2f) && !In(hips, hind - wide, 0.3f, 0.2f)) return room;

            bool In(Vector3 from, Vector3 to, float thick, float thin)
            {
                var way = to - from;
                var t = Math.Clamp(Vector3.Dot(eye - from, way) / Math.Max(1e-4f, way.LengthSquared()), 0, 1);
                var off = thick + (thin - thick) * t + air;
                return (eye - from - way * t).LengthSquared() < off * off;
            }
        }
        return near;

        Vector3 From(WorldPosition at) => WallSense.Delta(at, middle);
    }

    private bool Clear(in Place place, Vector3 to)
    {
        var (a, b, c, d) = (From(place.Hips, place), From(place.Root, place), From(place.Mid, place), From(place.Tip, place));
        // A little thicker than it is: nobody knows to a hand's breadth how it will lie there.
        var more = how.View.Spare;
        return Passes(to, a, b, 0.36f + more, 0.32f + more) && Passes(to, b, c, 0.32f + more, 0.27f + more) && Passes(to, c, d, 0.27f + more, 0.12f + more);

        static Vector3 From(WorldPosition at, in Place place) => WallSense.Delta(at, place.Chest);
        static bool Passes(Vector3 to, Vector3 from, Vector3 end, float thick, float thin)
        {
            for (var i = 0; i < 4; i++)
            {
                var at = Vector3.Lerp(from, end, i / 3f);
                var t = Math.Clamp(Vector3.Dot(at, to) / to.LengthSquared(), 0, 1);
                if ((at - to * t).Length() < thick + (thin - thick) * i / 3f) return false;
            }
            return true;
        }
    }
}
