// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// One dive of hers on one player's screen, from the moment she springs for it (what she does on the ground before that is <see cref="ChargeSeen"/>'s): with the second stroke of her wings she burns like a rocket up into the clouds; at the top it is an
/// ember, and the fire kindles in her anew; as she falls it grows round her in every second, a burning head with a long tail, and so does its light on the ground where she will strike; and then the blow: fire, the front of dust, stones, a cloud and what
/// smoulders in the crater. The looks are "dragon-dive-…" and "dragon-rage-…" in blocks/dragon.vfx.json (shaders/dive.hlsl, shaders/blast.hlsl, shaders/rage.hlsl; out/dragon/fight2/LOOKS.md, out/dragon/rage/RAGE.md). The blow is Orbital Strike's out of our own mod More Spells, smaller, its sounds are the
/// same files, and all of it has names of its own here: both mods run side by side.
/// What goes through the player's own view isn't here, and neither are the two sounds that have no place; whoever plays those finds their names here, and when the front is where (<see cref="FrontAt"/>).
/// </summary>
internal sealed class DiveSeen
{
    // ---- the blow, for whoever shakes the view
    /// <summary>The cue of the blow, and of the front as it goes over the player: loudest that many seconds after it begins.</summary>
    internal const string Blow = "dive-blow", Front = "dive-front";
    internal const double FrontSwells = 0.067;
    /// <summary>The front of dust, as the numbers of "dragon-dive-front" say it: metres from the middle at which it starts, metres a second there, and so many metres more it would get at the end.</summary>
    internal const double FrontFrom = 5, FrontRuns = 48, FrontGets = 62;
    /// <summary>After so many seconds it is thin dust that rolls out: nobody is struck by it any more.</summary>
    internal const double FrontDies = 1.6;

    /// <summary>Seconds after the blow at which the front is so many metres from its middle. Infinity: it doesn't come so far.</summary>
    internal static double FrontAt(double metres)
    {
        var far = Math.Max(0, metres - FrontFrom) / FrontGets;
        var at = far < 1 ? -FrontGets / FrontRuns * Math.Log(1 - far) : double.PositiveInfinity;
        return at <= FrontDies ? at : double.PositiveInfinity;
    }

    // ---- its sounds: art/sound/cues.py
    /// <summary>What comes down out of the sky, the ground as it breaks, the thunder that rolls after it, and one stone as it lands.</summary>
    internal static readonly DragonCue Falls = new("dive-fall", 700), Breaks = new("dive-break", 700), Rolling = new("dive-rolling", 700), StoneFalls = new("dive-stone", 170);
    internal static readonly IReadOnlyList<DragonCue> Cues = [Falls, Breaks, Rolling, StoneFalls];
    /// <summary>The sound of the fall begins so many seconds before the blow, so many metres over the place; the thunder rolls so high over it.</summary>
    internal const double FallsBefore = 1.55, FallsFrom = 74, RollsAt = 6;
    /// <summary>So many bundles of stones fly out of it (shaders/blast.hlsl, kind 9): the first lands so many seconds after the blow, each of the others so much later than the one before it.</summary>
    internal const int Stones = 17;
    internal const double FirstLands = 2.7, NextLands = 0.13;

    /// <summary>Where and when after the blow a bundle of stones comes down, as the shader has it.</summary>
    internal static (double After, Vector3 From) Lands(int stone)
    {
        var (x, z) = (Math.Cos(stone * 2.399963 + 0.22), Math.Sin(stone * 2.399963 + 0.22));
        var far = 36 + 26 * ((stone * 0.381966 + 0.27) % 1);
        return (FirstLands + NextLands * stone, new((float)(x * far), 0, (float)(z * far)));
    }

    // ---- her fall, by the clock of the rules (HuntWay.Dive.cs)
    /// <summary>Seconds from the top to the blow.</summary>
    internal static double Whole => HuntWay.StrikesIn;
    /// <summary>And at which she stops hanging there and tips over.</summary>
    internal const double TipsOver = HuntWay.TipsOver;
    /// <summary>The fire round her as she falls begins a moment before they have their own view back; and what the ground gets of it a little earlier still.</summary>
    internal const double Comes = RageCourse.Back + 0.1, Shines = RageCourse.Back + 0.3;
    /// <summary>The fire in her throat kindles so many seconds before she is at the top: as soon as she is through the clouds.</summary>
    private const double Kindles = 1.2;
    /// <summary>Up to so many metres a second she burns along her trunk, and from so many on the way she goes: she falls before she points down. And only while she rises or sinks at least so fast.</summary>
    private const float Leans = 10, Steers = 24, Sinks = 5;
    /// <summary>Metres from the joint of her head to the tip of her nose, at the size she is made as.</summary>
    private const float Nose = 1.1f;
    /// <summary>Metres over her breast from where the sky lights her edges as she hangs there.</summary>
    private const double Rim = 11;
    /// <summary>Where the light stands by which one sees her in the shot by day: metres from her breast to her side, up and ahead, however she tips over. What the red sky does to the picture by day leaves nothing of whatever lies in the shade.</summary>
    private static readonly Vector3 s_lamp = new(4, -6, 9);
    /// <summary>Seconds in which the way she burns follows her.</summary>
    private const double Follows = 0.08;
    /// <summary>Seconds without her on this screen, or after the blow should have come, after which her fire goes out.</summary>
    internal const double Lost = 0.5, Late = 2;

    // ---- the place, and the blow
    /// <summary>The ground round the place is told so many metres from its middle: there the sign and its light lie on it.</summary>
    internal const float Wide = 13;
    /// <summary>So many seconds before the blow whoever looks away is shown the way to it, at the edge of the picture.</summary>
    internal const double Points = 3.4;
    /// <summary>Metres from the middle to the rim of the bowl in which it smoulders.</summary>
    internal const float Bowl = 9;
    /// <summary>What of the blow is shown where the server shows less. The flash isn't there at all; what smoulders in the crater is there in full, for it says where she lies.</summary>
    internal const float Fewer = 0.5f;
    /// <summary>One moment of the blow that is said again, or that came so late: it isn't played twice, nor long after it.</summary>
    private const double Old = 0.5;

    /// <summary>The looks of the blow: seconds after it, and how long the game has to keep them.</summary>
    private static readonly (string Look, double After, double Lasts)[] s_blow =
        [(DragonKinds.RageWhite, 0, 1), (DragonKinds.RageBall, 0, 4.5), (DragonKinds.DiveFront, 0, 4.5), (DragonKinds.DiveStones, 0, 6), (DragonKinds.DiveCloud, 0.25, 9.5), (DragonKinds.DiveEmbers, 0.5, 11.5)];

    /// <summary>What burns on her while she is up there: which look, and how much of it there is.</summary>
    private sealed class Worn(string look)
    {
        internal readonly string Look = look;
        internal VfxHandle Handle;
        internal float Shines = float.NaN;
    }

    private readonly IFeltScreen _screen;
    private readonly EntityId _body;
    private readonly Worn _fire = new(DragonKinds.DiveFire), _streak = new(DragonKinds.DiveStreak), _light = new(DragonKinds.DiveLight), _kindles = new(DragonKinds.DiveKindles), _left = new(DragonKinds.DiveLicks), _right = new(DragonKinds.DiveLicks), _rim = new(DragonKinds.DiveRim),
        _comet = new(DragonKinds.RageComet), _head = new(DragonKinds.RageHead), _shine = new(DragonKinds.RageShine), _lamp = new(DragonKinds.DiveLamp);
    private WorldPosition _at;
    private Vector3 _goes = Vector3.UnitZ, _way, _looks;
    private float _hers = 1, _loud, _wide = 1;
    private bool _less, _top;
    private double _tops = double.NaN, _strikes = double.PositiveInfinity, _struck = double.PositiveInfinity;
    private double _stepped = double.NaN, _drawn = double.NegativeInfinity;
    private VfxHandle _sign, _edge;
    private SoundHandle _roars;
    private bool _over, _signed, _points, _fell, _seen;
    private int _blown, _landed;

    internal DiveSeen(IFeltScreen screen, DragonFeltWord word, double now)
    {
        (_screen, _body) = (screen, word.Body);
        Hears(word, now);
    }

    /// <summary>The blow has come.</summary>
    internal bool Struck => _struck < double.PositiveInfinity;

    /// <summary>She climbs for it, is at the top, the place is told, or she strikes. Whoever comes late hears only the last of it.</summary>
    internal void Hears(DragonFeltWord word, double now)
    {
        if (Struck || _over || word.Phase == DragonPhase.Over) return;
        // Once she has reached the top or the place is fixed, an earlier sign cannot move it or put off the fall.
        if (word.What == DragonDoes.Tops && _top || word.What == DragonDoes.Bomb && _signed && word.Phase == DragonPhase.Sign) return;
        (_at, _hers, _less, _way) = (word.At, word.Size / DragonNumbers.MadeAt, word.Less, word.Way);
        // What she still has to turn for the blow she turns in her fall. The film doesn't, and its light stays on the film's side of her.
        if (_looks == default || word.What == DragonDoes.Tops && word.Phase == DragonPhase.Sign) _looks = word.Way;
        if (word.What == DragonDoes.Bomb && word.Phase == DragonPhase.Now)
        {
            (_struck, _strikes, _wide) = (now, now, Math.Clamp(word.Hard, 0.5f, 1));
            Out();
            _screen.Sounds(Breaks, _at, 1);
            _screen.Sounds(Rolling, _at with { Y = _at.Y + RollsAt }, 1);
            return;
        }
        if (word.What == DragonDoes.Tops && word.Phase == DragonPhase.Sign)
        {
            if (double.IsNaN(_tops) || now + word.Seconds < _tops) (_tops, _strikes) = (now + word.Seconds, now + word.Seconds + Whole);
            return;
        }
        _strikes = now + (word.Seconds > 0 ? word.Seconds : Whole);
        if (!_top) (_top, _tops) = (true, word.What == DragonDoes.Tops ? now : Math.Min(now, _strikes - Whole));
        if (word.What != DragonDoes.Bomb) return;
        _signed = true;
        _sign = _screen.Lies(DragonKinds.DiveSign, _at, 1, word.Seconds, word.Ground.Count == DragonFeltWord.Bearings ? word.Ground : new float[DragonFeltWord.Bearings], word.Seconds + 0.5, 1);
    }

    /// <summary>She doesn't come: she is struck down up there, or flies off. After the blow it is too late for that.</summary>
    internal void CallsOff()
    {
        if (Struck || _over) return;
        _over = true;
        foreach (var look in (VfxHandle[])[_sign, _edge])
            if (!look.IsNone) _screen.Gone(look);
        Out();
    }

    /// <summary>At every step of the player's game.</summary>
    /// <returns>False: nothing of it is left to do.</returns>
    internal bool Step(double now)
    {
        if (_over) return false;
        if (Struck) return Blows(now - _struck);
        // Nobody said how it ended, or that she ever got there.
        if (now > (_top ? _strikes : _tops) + Late)
        {
            CallsOff();
            return false;
        }
        if (_signed && !_points && now >= _strikes - Points)
        {
            _points = true;
            var left = (float)(_strikes - now);
            if (left > 0.5f) _edge = _screen.Show(DragonKinds.DiveEdge, _at, Quaternion.Identity, 1, left, float.NaN, left + 0.5);
        }
        if (_top && !_fell && now >= _strikes - FallsBefore)
        {
            _fell = true;
            if (now < _strikes - FallsBefore + Old) _screen.Sounds(Falls, _at with { Y = _at.Y + FallsFrom }, 1);
        }
        Burns(now);
        return true;
    }

    /// <summary>The mod goes, the world does, or she dives again.</summary>
    internal void Stops()
    {
        CallsOff();
        Out();
        _over = true;
    }

    // ------------------------------------------------------------------------------------------------------------- her fire

    /// <summary>While she hangs there: how much fire is in her throat, and how red the sky is on her edges.</summary>
    /// <param name="since">Seconds since the top; before it below 0.</param>
    internal static (float Throat, float Rim) Kindled(double since) => (Soft(0.1, 1.5, since + Kindles) * (1 - Soft(3.0, 3.8, since + Kindles)), Soft(0, 0.5, since + Kindles) * (1 - Soft(2.8, 3.4, since + Kindles)));

    /// <summary>How much of a light of our own she needs in the shot, 0 to 1: only while that lasts, and only by day.</summary>
    /// <param name="left">Seconds to the blow.</param>
    internal static float Lit(double left, float day) => Soft(0.05, 0.45, day) * Soft(-RageCourse.Opens, 0.4 - RageCourse.Opens, -left) * (1 - Soft(-0.6 - RageCourse.Back, -RageCourse.Back, -left));

    /// <summary>How light it is outside at that hour, 0 at night to 1 at noon: when the day ends there is still a little.</summary>
    internal static float Day(double hours, double dayStart, double nightStart)
    {
        var day = nightStart - dayStart;
        if (!(day > 0 && day < 24)) return 0.5f;
        var since = ((hours - dayStart) % 24 + 24) % 24;
        return Soft(-0.25, 0.75, since < day ? Math.Sin(Math.PI * since / day) : -Math.Sin(Math.PI * (since - day) / (24 - day)));
    }

    /// <summary>While she hangs there her flames rise, 0. As she tips over they stream back along her, 1.</summary>
    internal static float Streams(double since) => Soft(TipsOver, TipsOver + 0.6, since);

    private static float Soft(double from, double to, double at)
    {
        var u = (float)Math.Clamp((at - from) / (to - from), 0, 1);
        return u * u * (3 - 2 * u);
    }

    private void Burns(double now)
    {
        if (_screen.Flying(_body, Slot.Chest) is not { } breast || _screen.Flying(_body, Slot.Generic03) is not { } neck || _screen.Flying(_body, Slot.Head) is not { } head)
        {
            if (_seen && now > _drawn + Lost) Out();
            return;
        }
        var (passed, first) = (double.IsNaN(_stepped) ? 0 : Math.Clamp(now - _stepped, 0, 0.25), !_seen);
        (_stepped, _drawn, _seen) = (now, now, true);
        var fast = breast.Goes.Length();
        var falls = Math.Abs(breast.Goes.Y) > Sinks ? Soft(Leans, Steers, fast) : 0;
        // Her neck looks down long before she tips over: her trunk says which way she lies.
        var lies = _screen.Flying(_body, Slot.Pelvis) is { } hips ? From(hips.At, breast.At) : From(breast.At, neck.At);
        var way = lies * (1 - falls) + breast.Goes * (falls / Math.Max(fast, 1));
        way = way.LengthSquared() < 0.1f ? _goes : Vector3.Normalize(way);
        _goes = first ? way : Vector3.Normalize(Vector3.Lerp(_goes, way, (float)(1 - Math.Exp(-passed / Follows))) + new Vector3(0, 0, 1e-5f));
        var turn = Along(_goes);
        var tip = Metres(breast.At, head.At) + From(neck.At, head.At) * Nose * _hers;
        var nose = Vector3.Transform(tip, Quaternion.Inverse(turn)) / _hers;
        // She may be a moment later up there than it was said: before that she doesn't kindle.
        var since = _top ? now - _tops : Math.Min(now - _tops, -0.001);
        var left = Whole - since;
        var heat = ChargeSeen.Burns(left, fast);
        var (throat, rim) = Kindled(since);
        Wears(_fire, heat, 1, breast.At, turn, [heat, fast, nose.X, nose.Y, nose.Z]);
        if (!_less) Wears(_streak, heat, 1, breast.At, turn, [heat, fast, nose.X, nose.Y, nose.Z]);
        Wears(_light, heat, MathF.Pow(heat, 1.3f), breast.At, turn, []);
        var streams = Streams(since);
        var bends = Vector3.Transform(Metres(breast.At, neck.At), Quaternion.Inverse(turn)) / _hers;
        Wears(_kindles, throat, throat, breast.At, turn, [throat, bends.X, nose.X, nose.Y, nose.Z, streams, bends.Y, bends.Z]);
        if (!_less) Wing(_left, throat, streams, turn, Slot.ArmL, Slot.HandL, Slot.FootRL);
        if (!_less) Wing(_right, throat, streams, turn, Slot.Block, Slot.HandR, Slot.FootRR);
        Comet(left, breast.At, breast.Goes);
        var lit = Lit(left, _screen.Day);
        if (lit > 0)
        {
            var from = Vector3.Transform(s_lamp * _hers, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(_looks.X, _looks.Z)));
            Wears(_lamp, lit, lit, new(breast.At.X + from.X, breast.At.Y + from.Y, breast.At.Z + from.Z), Quaternion.Identity, []);
        }
        else Ends(_lamp);
        Wears(_rim, rim, rim, breast.At with { Y = breast.At.Y + Rim * _hers }, Quaternion.Identity, []);
        // The roar of her own fire comes down with her.
        var loud = (float)ChargeSeen.FireLoud(left);
        if (_roars == SoundHandle.None)
        {
            if (loud > 0.01f) (_roars, _loud) = (_screen.Loops(ChargeSeen.Fire, _body, loud), loud);
        }
        else if (Math.Abs(loud - _loud) >= 0.02f) _screen.Louder(_roars, _loud = loud);
    }

    /// <summary>What everybody sees of her from below as she comes: a head of fire round her with a tail behind it, and the ground under her that gets lighter. Whoever stands right under her sees it grow as well: the tail is laid a little to the side for them.</summary>
    private void Comet(double left, WorldPosition breast, Vector3 goes)
    {
        if (left > Shines)
        {
            Ends(_shine);
            return;
        }
        var grows = ChargeSeen.Grows(left);
        var (aside, eye) = (Vector2.Zero, _screen.Eye());
        if (eye is { } from && new Vector2((float)(from.X - breast.X), (float)(from.Z - breast.Z)) is var to && to.Length() > 0.05f) aside = Vector2.Normalize(to) * float.Lerp(20, 9, grows);
        if (_signed) Wears(_shine, 1, 0.02f + 1.3f * MathF.Pow((float)Math.Clamp((RageCourse.Back - left) / RageCourse.Back, 0, 1), 1.8f), _at, Quaternion.Identity, []);
        if (left > Comes) return;
        Wears(_comet, 1, 1, breast, Quaternion.Identity, [0.45f + 0.55f * grows, goes.X, goes.Y, goes.Z, 2 - 0.5f * grows, aside.X, aside.Y]);
        Wears(_head, 1, 0.1f + 1.5f * grows, breast, Quaternion.Identity, [0.75f + 1.25f * grows, 1.5f - 0.3f * grows]);
    }

    /// <summary>The small flames on the bones of one wing, from the shoulder over the elbow to the joint of its foremost finger. A player who wants fewer effects goes without.</summary>
    private void Wing(Worn worn, float much, float streams, Quaternion turn, Slot shoulder, Slot elbow, Slot finger)
    {
        if (_screen.Flying(_body, shoulder) is not { } from || _screen.Flying(_body, elbow) is not { } bends || _screen.Flying(_body, finger) is not { } ends)
        {
            Ends(worn);
            return;
        }
        var hers = Quaternion.Inverse(turn);
        var (a, b) = (Vector3.Transform(Metres(from.At, bends.At), hers) / _hers, Vector3.Transform(Metres(from.At, ends.At), hers) / _hers);
        Wears(worn, much, 1, from.At, turn, [much, streams, a.X, a.Y, a.Z, b.X, b.Y, b.Z]);
    }

    /// <summary>One look on her: it begins as soon as there is something of it, goes with her, and ends when nothing is left.</summary>
    private void Wears(Worn worn, float much, float shines, WorldPosition at, Quaternion turn, ReadOnlySpan<float> numbers)
    {
        if (much <= 0.005f)
        {
            Ends(worn);
            return;
        }
        if (worn.Handle.IsNone)
        {
            (worn.Handle, worn.Shines) = (_screen.Begins(worn.Look, at, turn, _hers, numbers, shines), shines);
            return;
        }
        _screen.Moves(worn.Handle, at, turn);
        _screen.Tells(worn.Handle, numbers);
        if (Math.Abs(shines - worn.Shines) < 0.01f) return;
        worn.Shines = shines;
        _screen.Shines(worn.Handle, shines);
    }

    /// <summary>What flies burns out by itself. The ball round her head is two sprites that last a minute: when that look is only stopped, they stay standing where she struck. And a number told in the same step as the stop never gets to them,
    /// so the whole look has to go.</summary>
    private void Ends(Worn worn)
    {
        if (!worn.Handle.IsNone)
        {
            if (worn == _head) _screen.Gone(worn.Handle);
            else _screen.Stops(worn.Handle);
        }
        worn.Handle = VfxHandle.None;
    }

    /// <summary>Nothing burns on her any more. What already flies behind her burns out by itself.</summary>
    private void Out()
    {
        foreach (var worn in (Worn[])[_fire, _streak, _light, _kindles, _left, _right, _rim, _comet, _head, _shine, _lamp]) Ends(worn);
        if (_roars != SoundHandle.None) _screen.Quiet(_roars);
        _roars = SoundHandle.None;
        _seen = false;
    }

    private static Vector3 Metres(WorldPosition from, WorldPosition to) => new((float)(to.X - from.X), (float)(to.Y - from.Y), (float)(to.Z - from.Z));
    private static Vector3 From(WorldPosition from, WorldPosition to) => Metres(from, to) is var way && way.Length() > 0.05f ? Vector3.Normalize(way) : Vector3.Zero;
    /// <summary>Forward along this way, and up as far as that goes.</summary>
    internal static Quaternion Along(Vector3 way) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(way.X, way.Z)) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.Asin(Math.Clamp(way.Y, -1, 1)));

    // ------------------------------------------------------------------------------------------------------------- the blow

    private bool Blows(double since)
    {
        for (; _blown < s_blow.Length && since >= s_blow[_blown].After; _blown++)
        {
            var (look, after, lasts) = s_blow[_blown];
            if (since > after + Old || look == DragonKinds.RageWhite && (_less || !_screen.Flashes)) continue;
            var embers = look == DragonKinds.DiveEmbers;
            // Only the bowl lies some way: behind her.
            _screen.Show(look, _at, embers ? Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(_way.X, _way.Z)) : Quaternion.Identity, 1, embers ? Bowl * _wide : float.NaN, float.NaN, lasts, _less && !embers ? Fewer : 1);
        }
        for (; _landed < Stones && Lands(_landed) is var (at, from) && since >= at; _landed++)
            if (since < at + Old) _screen.Sounds(StoneFalls, new(_at.X + from.X, _at.Y + from.Y, _at.Z + from.Z), 1);
        return _blown < s_blow.Length || _landed < Stones;
    }
}
