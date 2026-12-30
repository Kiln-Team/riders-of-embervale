// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the wind of her storm does to this player just now.</summary>
/// <param name="Strength">0: nothing, 1: a whole gust.</param>
/// <param name="Way">Which way it drives them, level, one metre long.</param>
/// <param name="Gains">Metres a second they win against it; below 0 it drives them.</param>
internal readonly record struct StormFelt(float Strength, Vector3 Way, float Gains);

/// <summary>
/// One storm of hers on one player's screen, after <see cref="StormCourse"/>: the ring of fire where it burns, the air she draws in, a front of dust for each beat of her wings, the wind between them, and what of it goes
/// through this player's own view and ears. The shaders (storm.hlsl, gust.hlsl) have no time table of their own: they are told where the ring is and how hard it blows at every step.
/// </summary>
internal sealed class Storm
{
    // ---- the ring
    /// <summary>Seconds after it was said in which the ring comes up out of the ground: from, to. And half as long, if nobody said a sign.</summary>
    private const double Lights = 0.1, Lit = 1.6;
    /// <summary>Seconds after it is over until the flames have sunk, until what glows there begins to go out, and until nothing is left; and how high it still stands as it only glows.</summary>
    internal const double Sinks = 1.2, Glows = 2.4, Gone = 3.6;
    private const double Coals = 0.1;
    /// <summary>A front that reaches the ring drives its flames up at once, holds them, and they come down slowly: seconds after it. And so much of it stays as long as the wind blows at all.</summary>
    private const double Flares = 0.22, Holds = 0.35, Calms = 1.15, Steady = 0.16;
    /// <summary>Its lights: so many, beside one another so many metres along the ring where it is nearest to the picture, so high, and so far inside of it.</summary>
    private const int Lamps = 3;
    private const float Aside = 13, High = 2.2f, Inside = 0.4f;
    /// <summary>Metres from the middle within which no place of the ring is the nearest: there they stand all round.</summary>
    private const float Middle = 5;
    /// <summary>Radians a second they go along the ring at the most. Who runs round in it farther out is never so fast; past the middle they would jump from one side to the other.</summary>
    private const double Follows = 1.5;

    // ---- the ground, as in shaders/storm_places.hlsli
    /// <summary>The ground is told at so many bearings, on the circle where the ring comes to rest and on one of so many metres, in quarters of a metre.</summary>
    internal const int Bearings = 14;
    internal const float Wide = 40;
    /// <summary>Seconds in which the ground under the ring's last place becomes what the storm says it is; its sign knew only the ground far out.</summary>
    private const double Learns = 1;

    // ---- the wind
    /// <summary>Of what blows round the picture so much is the steady wind; the rest is the gust that is just there.</summary>
    private const double Blows = 0.4;
    /// <summary>Seconds a front and what it tears along are drawn at the longest, and in which all of it goes when she is struck down.</summary>
    internal const double Front = 3.4, Breaks = 0.4;
    /// <summary>Seconds after her first beat, or after it is over, until nothing is left of the air she drew in and of what tore past the picture.</summary>
    internal const double Lets = 1;

    // ---- the player's own view
    /// <summary>Metres it trembles in a whole gust, and is pressed back by one; so much of both is left for who wins against it. Seconds after the front came at which it is.</summary>
    internal const double Trembling = 0.03, Presses = 0.22, Winning = 0.4, After = 0.08;
    /// <summary>And of a gust that doesn't push them: such a share.</summary>
    internal const float Beside = 0.5f;
    /// <summary>Seconds by which the sound of a gust begins before it, and in which it dies down after it: between two of them one has to hear that it is stiller.</summary>
    private const double Swells = 0.12, Settles = 0.2;
    /// <summary>Metres above or below her place on the ground at which nobody feels it.</summary>
    private const double Over = 9;

    private readonly IFeltScreen _screen;
    private readonly EntityId _body;
    private readonly WorldPosition _at;
    private readonly StormCourse _course;
    private readonly double _heard;
    private readonly bool _less, _signed, _day;
    private readonly float[] _far;
    private float[] _near, _nearer;
    private double _nearSince = double.PositiveInfinity;
    private double _zero, _ends = double.PositiveInfinity, _broke = double.PositiveInfinity, _stepped = double.NaN;
    private float[] _ground = [];
    private float _told = float.NaN, _toldWind = float.NaN, _toldRush = float.NaN;

    private readonly List<VfxHandle> _ring = [], _lamps = [];
    private readonly List<(VfxHandle Look, double Since)> _fronts = [];
    private readonly float[] _shines = new float[Lamps];
    /// <summary>Where the one that is nearest to the picture stands, and how far the others are from it: radians.</summary>
    private double _nearest = double.NaN, _beside;
    private VfxHandle _drawn, _wind, _rush;
    private double _drawnSince;
    private int _pushed, _pressed;
    private readonly AirWind? _air, _fire;

    /// <param name="word">Its sign, or for who came late the storm itself.</param>
    internal Storm(IFeltScreen screen, DragonFeltWord word, double now)
    {
        (_screen, _body, _at, _heard, _less, _signed) = (screen, word.Body, word.At, now, word.Less, word.Phase == DragonPhase.Sign);
        _course = new(Math.Clamp(word.Reach, StormCourse.Ring, 63));
        (Waits, _zero) = (_signed, _signed ? now + word.Seconds : now);
        // Seven heights as far out as the ring lights up: nearer to the middle the ground is taken to rise evenly. The storm itself says those where the ring comes to rest.
        var said = word.Ground.Count == DragonFeltWord.Bearings ? word.Ground : new float[DragonFeltWord.Bearings];
        _near = _signed ? [.. said.Select(h => h * StormCourse.Ring / _course.From)] : [.. said];
        _far = _signed ? [.. said.Select(h => h * Wide / _course.From)] : [.. said.Select(h => h * Wide / StormCourse.Ring)];
        _nearer = _near;
        _ground = Words(_near, _far);
        if (screen.Winds is { } winds) (_air, _fire) = (new(winds, DragonKinds.StormWind, DragonKinds.StormHowl, Settles), new(winds, DragonKinds.StormFire, null));
        while (_pushed < StormCourse.Pushes.Count && now - _zero > StormCourse.Pushes[_pushed]) _pushed++;
        _pressed = _pushed;

        // One of the two for as long as it lasts, though the sun may go down meanwhile: it is over in a quarter of a minute.
        _day = screen.Bright;
        _ring.Add(Shows(_day ? DragonKinds.StormRingDay : DragonKinds.StormRing, RingWord(now)));
        if (!_less) _ring.Add(Shows(DragonKinds.StormLicks, RingWord(now)));
        Follow(now, 0, screen.Eye());
        for (var i = 0; i < (_less ? 1 : Lamps); i++) _lamps.Add(_screen.Show(DragonKinds.StormLight, Lamp(i, now), Quaternion.Identity, 1, float.NaN, float.NaN, IFeltScreen.UntilStops));
        if (_pushed == 0)
        {
            (_drawn, _drawnSince) = (Shows(DragonKinds.StormDrawn, (float)(_zero + StormCourse.Pushes[0] - now)), now);
            if (_signed) _screen.Sounds(DragonKinds.StormLights, _body, 1);
        }
    }

    /// <summary>She hangs over the middle: from here on its seconds count, and the ground is known where the ring will stand.</summary>
    internal void Begins(DragonFeltWord word, double now)
    {
        if (_ends < double.PositiveInfinity) return;
        (Waits, _zero) = (false, now);
        if (word.Ground.Count == DragonFeltWord.Bearings) (_nearer, _nearSince) = ([.. word.Ground], now);
        // The draught ends with her first beat, whenever that is.
        if (!_drawn.IsNone) _screen.Turns(_drawn, 0, (float)(_zero + StormCourse.Pushes[0] - _drawnSince));
    }

    /// <summary>It is over, or she is struck down in the middle of it: no wind any more and no front, and the ring sinks.</summary>
    internal void Ends(double now)
    {
        if (_ends < double.PositiveInfinity) return;
        _ends = now;
        if (now - _zero < StormCourse.Over - 0.5) _broke = now;
        // Nothing draws the air in any more: it flies on for a moment, as after a beat.
        if (!_drawn.IsNone && now < _zero + StormCourse.Pushes[0]) _screen.Turns(_drawn, 0, (float)Math.Max(now - _drawnSince, 0.1));
    }

    /// <summary>Only its sign has been said.</summary>
    internal bool Waits { get; private set; }
    /// <summary>It is going on: the same word twice begins no second one.</summary>
    internal bool Runs(double now) => now < _ends;

    /// <summary>Metres the view trembles in it at this moment, as far as this player wants to feel it.</summary>
    internal double Trembles { get; private set; }

    /// <summary>At every step of the player's game.</summary>
    /// <returns>False: nothing of it is left.</returns>
    internal bool Step(double now)
    {
        var t = now - _zero;
        // Its end is said; if that is lost, it ends by itself.
        if (_ends == double.PositiveInfinity && t > StormCourse.Over + 1) Ends(now);
        if (now >= _ends + Gone)
        {
            Stops();
            return false;
        }
        var passed = double.IsNaN(_stepped) ? 0 : Math.Clamp(now - _stepped, 0, 0.25);
        _stepped = now;
        Lies(now);

        var eye = _screen.Eye();
        var word = RingWord(now);
        if (word != _told)
        {
            _told = word;
            foreach (var look in _ring) _screen.Turns(look, 0, word);
        }
        var bright = (float)(Math.Pow(Grown(now), 0.6) * (0.75 + 0.6 * Flare(now)));
        Follow(now, passed, eye);
        for (var i = 0; i < _lamps.Count; i++)
        {
            _screen.Moves(_lamps[i], Lamp(i, now), Quaternion.Identity);
            if (Math.Abs(bright - _shines[i]) < 0.02f) continue;
            _shines[i] = bright;
            _screen.Shines(_lamps[i], bright);
        }

        while (_ends == double.PositiveInfinity && _pushed < StormCourse.Pushes.Count && t >= StormCourse.Pushes[_pushed])
        {
            // One that is long gone isn't sent after them: the picture hung.
            if (t - StormCourse.Pushes[_pushed++] > 0.5) continue;
            _fronts.Add((Shows(DragonKinds.StormGust, 0, Front), now));
            if (!_less) _fronts.Add((Shows(DragonKinds.StormTorn, 0, Front), now));
            _screen.Sounds(DragonKinds.StormBeat, _body, 1);
        }
        if (_broke < double.PositiveInfinity)
            foreach (var (look, _) in _fronts)
            {
                var left = 1 - (now - _broke) / Breaks;
                if (left > 0) _screen.Turns(look, 0, -(float)left);
                else _screen.Gone(look);
            }
        _fronts.RemoveAll(f => now - f.Since > Front || now - _broke >= Breaks);
        if (now > Math.Min(_zero + StormCourse.Pushes[0], _ends) + Lets) Away(ref _drawn);

        Wind(t, now, eye);
        Feels(t, now);
        Hears(t, now, passed, eye);
        return true;
    }

    /// <summary>The mod goes, the world does, or another storm begins.</summary>
    internal void Stops()
    {
        foreach (var light in _lamps) _screen.Stops(light);
        foreach (var look in _ring.Concat(_fronts.Select(f => f.Look)).Append(_drawn).Append(_wind).Append(_rush))
            if (!look.IsNone) _screen.Gone(look);
        _ring.Clear();
        _lamps.Clear();
        _fronts.Clear();
        (_drawn, _wind, _rush, Trembles) = (VfxHandle.None, VfxHandle.None, VfxHandle.None, 0);
        _air?.End();
        _fire?.End();
    }

    // ---- what is told

    /// <summary>In the same number: it burns before a bright sky.</summary>
    internal const float DayWord = 64 * 65536;
    /// <summary>Where the ring is, how it flares and how high it stands, in the one number its shader takes: sixteenths of a metre, 1024 and 65536 times 0 to 63.</summary>
    internal static float RingWord(float far, double flare, double grown) =>
        (float)(Math.Clamp(Math.Round(far * 16), 0, 1023) + 1024 * Math.Round(63 * Math.Clamp(flare, 0, 1)) + 65536 * Math.Round(63 * Math.Clamp(grown, 0, 1)));

    private float RingWord(double now) => RingWord(_course.RingAt(Math.Min(now, _ends) - _zero), Flare(now), Grown(now)) + (_day ? DayWord : 0);

    /// <summary>0 to 1: how high the ring stands. It comes up as it is said, and sinks when it is over; for a while its place still glows.</summary>
    private double Grown(double now)
    {
        var since = now - _heard;
        var up = _signed ? Smooth(Lights, Lit, since) : Smooth(0, Lit / 2, since);
        if (now <= _ends) return up;
        var over = now - _ends;
        return up * (1 - (1 - Coals) * Smooth(0, Sinks, over)) * (1 - Smooth(Glows, Gone, over));
    }

    private double Flare(double now)
    {
        var (t, most) = (now - _zero, 0.0);
        foreach (var push in StormCourse.Pushes)
        {
            // A front that was on its way as she was struck down never gets there.
            if (push + StormCourse.Ring / StormCourse.FrontRuns + _zero > _broke) break;
            var since = t - push - StormCourse.Ring / StormCourse.FrontRuns;
            if (since <= 0) break;
            most = Math.Max(most, Smooth(0, Flares, since) * (1 - Smooth(Holds, Calms, since)));
        }
        return now < _ends ? Math.Max(most, Steady * StormCourse.Wind(t)) : most;
    }

    private static double Smooth(double from, double to, double x)
    {
        var q = Math.Clamp((x - from) / (to - from), 0, 1);
        return q * q * (3 - 2 * q);
    }

    /// <summary>How the ground lies, in the seven numbers both shaders take: two bearings in each, and of each the height near and far.</summary>
    /// <param name="near">Metres over the middle at the seven bearings of the word, <see cref="StormCourse.Ring"/> metres out; <paramref name="far"/> at <see cref="Wide"/>.</param>
    internal static float[] Words(IReadOnlyList<float> near, IReadOnlyList<float> far)
    {
        var words = new float[Bearings / 2];
        for (var i = 0; i < words.Length; i++) words[i] = One(near[i], far[i]) + 4096 * One(Between(near, i), Between(far, i));
        return words;

        // Half way to the next one, on a round line through four of them: a straight one would cut off a tenth of every slope.
        static float Between(IReadOnlyList<float> high, int i) => (9 * (high[i] + high[(i + 1) % high.Count]) - high[(i + high.Count - 1) % high.Count] - high[(i + 2) % high.Count]) / 16;

        static int One(float near, float far) => Quarters(near) + 64 * Quarters(far);
        static int Quarters(float high) => (int)MathF.Round(Math.Clamp(high * 4 + 32, 0, 63));
    }

    /// <summary>Metres the ground lies over the middle there, as the shaders read it out of these numbers.</summary>
    internal static float Height(IReadOnlyList<float> words, double bearing, float far)
    {
        var x = (bearing / Math.Tau % 1 + 1) % 1 * Bearings;
        var (i, q) = ((int)x % Bearings, (float)Smooth(0, 1, x - Math.Floor(x)));
        var (one, next) = (Of(i), Of((i + 1) % Bearings));
        var (near, wide) = (float.Lerp(one.Near, next.Near, q), float.Lerp(one.Far, next.Far, q));
        return far < StormCourse.Ring ? near * far / StormCourse.Ring : float.Lerp(near, wide, Math.Min((far - StormCourse.Ring) / (Wide - StormCourse.Ring), 1.3f));

        (float Near, float Far) Of(int bearing)
        {
            var word = (int)words[bearing / 2];
            if (word == 0) return default;
            word = bearing % 2 == 1 ? word >> 12 : word & 4095;
            return (((word & 63) - 32) / 4f, ((word >> 6) - 32) / 4f);
        }
    }

    private void Lies(double now)
    {
        if (_nearer == _near) return;
        var share = (float)Math.Clamp((now - _nearSince) / Learns, 0, 1);
        var words = Words([.. _near.Zip(_nearer, (a, b) => float.Lerp(a, b, share))], _far);
        for (var i = 0; i < words.Length; i++)
            if (words[i] != _ground[i])
                foreach (var look in _drawn.IsNone ? _ring : _ring.Append(_drawn)) _screen.Turns(look, i + 1, words[i]);
        _ground = words;
        if (share >= 1) _near = _nearer;
    }

    private VfxHandle Shows(string look, float number0, double lasts = IFeltScreen.UntilStops) => _screen.Lies(look, _at, 1, number0, _ground, lasts, 1);

    /// <summary>Its lights: in the ring, where that is nearest to the picture, and on both sides of it.</summary>
    private void Follow(double now, double passed, WorldPosition? eye)
    {
        var from = eye ?? _at;
        var (x, z) = (from.X - _at.X, from.Z - _at.Z);
        var (nearest, beside) = (Math.Atan2(x, z), x * x + z * z > Middle * Middle ? Aside / _course.RingAt(Math.Min(now, _ends) - _zero) : Math.Tau / Lamps);
        if (double.IsNaN(_nearest)) (_nearest, _beside) = (nearest, beside);
        var most = Follows * passed;
        _nearest += Math.Clamp(Math.IEEERemainder(nearest - _nearest, Math.Tau), -most, most);
        _beside += Math.Clamp(beside - _beside, -most, most);
    }

    private WorldPosition Lamp(int i, double now)
    {
        var bearing = _nearest + i switch { 0 => 0, 1 => 1, _ => -1 } * _beside;
        var out_ = _course.RingAt(Math.Min(now, _ends) - _zero) - Inside;
        return new(_at.X + Math.Sin(bearing) * out_, _at.Y + Height(_ground, bearing, out_) + High, _at.Z + Math.Cos(bearing) * out_);
    }

    // ---- the wind and who stands in it

    /// <summary>From her first beat until her last front is gone, though it is over by then; and no longer than until she is struck down.</summary>
    private bool Blowing(double t, double now) => now < _broke && t >= StormCourse.Pushes[0] && t < StormCourse.Pushes[^1] + Front;

    private void Wind(double t, double now, WorldPosition? eye)
    {
        // Struck down, it goes as fast as her fronts do.
        var left = 1 - Smooth(0, Breaks, now - _broke);
        if (t < StormCourse.Pushes[0] || t >= StormCourse.Pushes[^1] + Front || left <= 0 || eye is not { } at)
        {
            Away(ref _wind);
            return;
        }
        var far = Flat(at);
        var hard = (float)(left * Math.Min(1, Blows * StormCourse.Wind(t) + (1 - Blows) * StormCourse.Gust(t, far) * StormCourse.Share(far)));
        if (_wind.IsNone) (_wind, _toldWind) = (Shows(DragonKinds.StormBlows, hard), hard);
        else if (Math.Abs(hard - _toldWind) > 0.02f) _screen.Turns(_wind, 0, _toldWind = hard);
    }

    /// <summary>The player's own view: it trembles, lines tear past its edges, and with each gust it is pressed back a little. Who wins against it feels less of all that.</summary>
    private void Feels(double t, double now)
    {
        Trembles = 0;
        var rush = 0f;
        if (Blowing(t, now) && DragonFeel.Share(_screen.Wanted) is > 0 and var wanted && _screen.Here() is { } here && Math.Abs(here.Y - _at.Y) < Over)
        {
            var (x, z, far) = (here.X - _at.X, here.Z - _at.Z, Flat(here));
            var out_ = far > 0.1f ? new Vector3((float)(x / far), 0, (float)(z / far)) : Vector3.UnitZ;
            var gust = StormCourse.Gust(t, far);
            // Nothing blows at who isn't in it, as one who only looks on: they feel it pass, no more.
            var felt = _screen.Pushed ?? new(Beside * gust * StormCourse.Share(far), out_, -1);
            var much = Math.Clamp(felt.Strength, 0, 1) * wanted * (felt.Gains > 0 ? Winning : 1);
            (Trembles, rush) = (Trembling * much, (float)much);
            while (_pressed < _pushed && t >= StormCourse.Pushes[_pressed] + far / StormCourse.FrontRuns + After)
                // As hard as this gust will be, though it only begins to swell.
                if (t - StormCourse.Pushes[_pressed++] - far / StormCourse.FrontRuns < 0.4 && far < StormCourse.FrontTo && much > 0.01)
                    _screen.Knock(now, felt.Way, Presses * Math.Min(1, much / Math.Max(gust, 0.3)), true);
        }
        if (rush <= 0 && _rush.IsNone) return;
        if (_rush.IsNone) (_rush, _toldRush) = (Shows(DragonKinds.StormRush, Math.Max(rush, 0.001f)), rush);
        else if (Math.Abs(rush - _toldRush) > 0.02f || rush == 0 && _toldRush > 0) _screen.Turns(_rush, 0, _toldRush = rush);
        if (now > _ends + Lets && !Blowing(t, now)) Away(ref _rush);
    }

    /// <summary>What nobody sees any more. Its pieces are made once and live long: none of them may stay.</summary>
    private void Away(ref VfxHandle look)
    {
        if (!look.IsNone) _screen.Gone(look);
        look = VfxHandle.None;
    }

    /// <summary>The wind swells with each gust and roars at its height; before the first of them the air is drawn in. The ring is heard the nearer one is to it.</summary>
    private void Hears(double t, double now, double passed, WorldPosition? eye)
    {
        if (_air is null || _fire is null) return;
        var (wind, fire) = (default(WindLevels), 0.0);
        if (eye is { } at)
        {
            var far = Flat(at);
            var near = WindLevels.Closeness(far, StormCourse.FrontTo, 2 * StormCourse.FrontTo);
            if (Blowing(t, now))
            {
                // A loop takes a while to swell (AirWind): it begins as much earlier, or the gust is past before it is loud.
                var gust = StormCourse.Gust(t + Swells, far) * Math.Max(StormCourse.Share(far), 0.5);
                wind = new((0.26 * StormCourse.Wind(t) + 0.74 * gust) * near, (0.05 * StormCourse.Wind(t) + 0.95 * gust * gust) * near);
            }
            else if (now < _ends) wind = new(0.4 * Smooth(0, StormCourse.Pushes[0], now - _heard) * near, 0);
            fire = Grown(now) * (0.7 + 0.3 * Flare(now)) * WindLevels.Closeness(Math.Abs(far - _course.RingAt(Math.Min(now, _ends) - _zero)), 3, 34);
        }
        var loud = Math.Clamp(_screen.Volume, 0, 1);
        _air.Step(passed, now, wind, loud);
        _fire.Step(passed, now, new(fire, 0), loud);
    }

    private float Flat(WorldPosition place) => (float)Math.Sqrt(Math.Pow(place.X - _at.X, 2) + Math.Pow(place.Z - _at.Z, 2));
}
