// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// How the last act begins, on one player's screen (out/dragon/rage/RAGE.md): a glow comes up in her breast and runs out under her skin with every beat of her heart, fire creeps out from her claws, the ground breaks open; with her
/// roar all of it goes out of her at once; then she draws it back in, in three pulls, holds her breath and springs, and with the second stroke of her wings she burns. The looks are "dragon-rage-…" in blocks/dragon.vfx.json
/// (shaders/rage.hlsl on her, shaders/scorch.hlsl round her). All of it goes by the second of her charge, which every word of the server's carries: whoever comes late sees it as it is by then. From the top on it is her dive
/// (<see cref="DiveSeen"/>); the glow of her own scales is <see cref="DragonGlow"/>'s, and what goes through the view is <see cref="DragonFeels"/>'.
/// </summary>
internal sealed class ChargeSeen
{
    // ---- by the second of her charge, as shaders/rage.hlsli has them
    /// <summary>She stands there and the glow begins; the sky turns; she roars; her hands strike the ground, and she winds herself up in three pulls; she holds her breath; and springs.</summary>
    internal const double Glows = 2.5, Reddens = RageCourse.Begins - RageCourse.Reddens, Roars = 6.66, Falls = 8.98, Second = 10.5, Third = 12, Holds = 13.75, Springs = RageCourse.Charges;
    /// <summary>Not a spark is drawn in any more and nothing beats: the moment of silence before she springs begins.</summary>
    internal const double Still = Holds - 0.03;
    /// <summary>The second stroke, with fire; and the clouds are behind her.</summary>
    internal const double Strokes = RageCourse.Begins - 10.5, Clouds = RageCourse.Begins - 8.8;
    /// <summary>Metres over the ground at which those clouds hang.</summary>
    private const float CloudsAt = 163;
    /// <summary>Seconds without a word of the server's after which it is over, as long as she is on the ground: it is said again every second. And without her on this screen, until nothing hangs on her any more.</summary>
    internal const double Unsaid = 4, Lost = 0.5;
    /// <summary>What begins in one moment isn't played so much later.</summary>
    private const double Old = 0.5;
    /// <summary>Metres from the middle of the place at which the ground is asked for how high it lies there, as shaders/scorch.hlsl counts it.</summary>
    private const float Wide = 8;
    /// <summary>Her wrist has no slot: it is so many metres down her forearm, at the size she is made as (<see cref="DiveSeen"/>).</summary>
    private const float Forearm = 3.34f;

    private static readonly (double At, float Is)[] s_stays =
        [(0, 0), (2.5, 0), (3, 0.07f), (4, 0.16f), (5, 0.28f), (6, 0.42f), (6.6, 0.62f), (7, 1), (8.2, 0.92f), (8.9, 0.80f), (10.4, 0.62f), (11.4, 0.45f), (12, 0.40f), (13.2, 0.16f), (13.75, 0.08f), (14, 0.07f), (14.1, 0.30f), (15, 0.30f), (15.5, 1), (17, 0.85f), (30, 0.8f)];
    private static readonly (double At, float Is)[] s_heart =
        [(0, 0), (2.5, 0), (3, 0.45f), (4, 0.70f), (5, 0.95f), (6, 1.10f), (7, 1.20f), (8.4, 1.1f), (9, 1.15f), (10.5, 1.35f), (12, 1.55f), (13.4, 1.8f), (13.98, 1.9f), (14.05, 0.8f), (15, 1), (15.5, 0.8f), (30, 0.6f)];
    private static readonly (double At, float Is)[] s_reach =
        [(0, 0), (2.5, 0.1f), (3, 1.4f), (4, 3.4f), (5, 5.6f), (6, 9), (6.8, 15), (9, 15), (10.2, 10), (10.5, 10), (11.6, 6), (12, 6), (13.3, 1.2f), (14, 0.6f), (15, 0.8f), (15.5, 15), (30, 15)];

    /// <summary>How much of the light stays under her skin between two beats; and how far down her limbs it has got, metres from her heart. As she winds herself up it goes back into her breast.</summary>
    internal static float Stays(double at) => Keys(s_stays, at);
    internal static float Reach(double at) => Keys(s_reach, at);

    /// <summary>How far she is wound up, 0 to 1.</summary>
    internal static float Wound(double at) => 0.30f * Soft(Falls, Falls + 0.9, at) + 0.35f * Soft(Second, Second + 0.9, at) + 0.35f * Soft(Third, Third + 1.2, at);

    /// <summary>Her heart as the music has it: a strong beat on each full second and a weaker one a quarter of a second later; from the moment her hands strike on every half second, the weaker one closer behind it, and each a little stronger
    /// than the one before. None while she holds her breath.</summary>
    internal static float Beat(double at)
    {
        if (at < Glows || at > Holds - 0.03) return 0;
        var quick = at > Falls - 0.08;
        var (lasts, then) = quick ? (0.5, 0.17) : (1.0, 0.25);
        var since = at % lasts;
        static float One(double x) => Soft(-0.03, 0.04, x) * (float)Math.Exp(-Math.Max(x, 0) / 0.15);
        return (One(since) + (since > lasts - 0.1 ? One(since - lasts) : 0) + 0.55f * One(since - then)) * (quick ? 1 + 0.05f * (float)Math.Max(0, at - 9) : 1);
    }

    /// <summary>The fire in her breast, 0 to about 2.</summary>
    /// <param name="steady">For somebody who doesn't want flashes: it glows as much, and doesn't beat.</param>
    internal static float Heart(double at, bool steady = false)
    {
        var beat = at >= Still ? 0.75f : steady ? 0.35f : Beat(at);
        var before = 0.26f + 0.95f * beat;
        var full = float.Lerp(before, 0.55f + 0.6f * beat, Soft(6, 7, at));
        return Keys(s_heart, at) * float.Lerp(full, 1.05f, Soft(13.4, Holds, at) * (1 - Soft(13.99, 14.03, at)));
    }

    /// <summary>What glows in her own scales goes to so much, 0 to 1, in so many seconds from then on: it swells with each strong beat and falls back after it; with her roar it is all there; as she winds herself up it goes back into her breast; and
    /// with the second stroke of her wings it is all there again.</summary>
    internal static (float Share, double Within) GlowsTo(double at)
    {
        if (at < Glows) return (DragonGlow.Least, 0.8);
        if (at < Still)
        {
            var lasts = at > Falls - 0.08 ? 0.5 : 1.0;
            var beat = Math.Floor((at + Swells) / lasts) * lasts;
            var since = at - beat;
            // Up to the beat, and down again after it; then it stays there until the next one.
            var (then, much) = since < Peaks ? (beat + Peaks, 1f) : (beat + Fades, 0.12f);
            var calm = Soft(6.4, 7, then) * (1 - Soft(8.2, 8.8, then));
            return (MathF.Round(Stays(then) * (float.Lerp(0.26f, 0.92f, calm) + float.Lerp(0.52f, 0.10f, calm) * much), 3), Math.Max(then - at, 0.03));
        }
        foreach (var (when, much) in s_glows)
            if (at < when) return (much, when - at);
        return (s_glows[^1].Much, 0.1);
    }
    private const double Swells = 0.03, Peaks = 0.04, Fades = 0.36;
    private static readonly (double When, float Much)[] s_glows = [(Springs - 0.03, 0.07f), (Springs + 0.1, 0.3f), (Springs + 1, 0.301f), (Strokes, 1), (17, 0.85f), (17.9, 0.5f)];

    /// <summary>How much she burns on her way, 0 to 1: nothing before the second stroke of her wings; all of her is a rocket up to the clouds; an ember while she hangs there; and from then on more in every second, so that one sees from right
    /// under her that she comes.</summary>
    /// <param name="left">Seconds to her blow.</param>
    /// <param name="fast">Metres a second.</param>
    internal static float Burns(double left, float fast)
    {
        if (left > RageCourse.Begins - Strokes) return 0;
        var by = Math.Min(1, 0.12f + 0.88f * MathF.Pow(Math.Clamp((fast - 8) / 50, 0, 1), 1.5f));
        return left > RageCourse.Top + 0.1
            ? Math.Max(by, 0.9f * Soft(-10.6, -10.3, -left)) * Soft(-10.5, -10.35, -left) * (1 - 0.8f * Soft(-8.9, -8, -left))
            : Math.Max(by, 0.08f + 0.92f * Soft(-7, -2.2, -left));
    }

    /// <summary>How large the fire round her has grown as she falls, 0 to 1, from the moment they have their own view back.</summary>
    internal static float Grows(double left) => 0.12f + 0.88f * MathF.Pow((float)Math.Clamp((RageCourse.Back - left) / 5.6, 0, 1), 1.2f);

    /// <summary>One look that is led from step to step, and between which seconds of her charge.</summary>
    /// <param name="fewer">Somebody who wants fewer effects does without.</param>
    private sealed class Led(string look, double from, double to, bool fewer = false)
    {
        internal readonly string Look = look;
        internal readonly double From = from, To = to;
        internal readonly bool Fewer = fewer;
        internal VfxHandle Handle;
        internal float Shines = float.NaN;
    }

    /// <summary>One that begins with a moment, and how long the game has to keep it.</summary>
    /// <param name="Said">Only when the server has said that she springs: before that she may still be called off.</param>
    private readonly record struct Moment(string Look, double At, double Lasts, bool OnHer = false, bool Said = true, bool Flash = false);

    private const double Skin = RageCourse.Begins - 6.2, Leaves = Springs + 2;
    private static readonly Moment[] s_moments =
    [
        new(DragonKinds.RageBlast, 6.70, 4, Said: false), new(DragonKinds.RageLaunch, Springs, 5), new(DragonKinds.RageFlash, Springs, 1, Flash: true),
        new(DragonKinds.RageSecond, RageCourse.Begins - 10.37, 5, OnHer: true), new(DragonKinds.RageBlast, RageCourse.Begins - 10.2, 4),
    ];

    // ---- its sounds (art/sound/cues.py), as the film has them
    private const double Carries = 700;
    /// <summary>Not a sound of it from here to her first stroke: she holds her breath, and so does the music. And so long a sound takes to go out (LiveBreaths.Quiet).</summary>
    internal const double Hush = 12.24, GoesOut = 0.25;
    /// <summary>As long as she is on the ground they are at their full strength so many metres from her, and gone at so many.</summary>
    internal const float HeardWell = 45, HeardTo = 150;
    private static readonly DragonCue s_breath = new("rage-breath", Carries), s_gasp = new("rage-gasp", Carries), s_draws = new("rage-draws", Carries), s_growl = new("rage-growl", Carries), s_tail = new("rage-tail", Carries), s_claws = new("rage-claws", Carries),
        s_groan1 = new("rage-groan-1", Carries), s_groan2 = new("rage-groan-2", Carries), s_groan3 = new("rage-groan-3", Carries), s_skin = new("rage-skin", Carries), s_lands = new("rage-lands", Carries), s_bursts = new("rage-bursts", Carries),
        s_booms = new("rage-booms", Carries), s_wings = new("rage-wings", Carries), s_snarl = new("rage-snarl", Carries), s_roar = new("rage-roar", Carries), s_lights = new("rage-lights", Carries), s_rushes = new("rage-rushes", Carries), s_tips = new("rage-tips", Carries);
    /// <summary>What burns on her all the way (<see cref="DiveSeen"/> leads it), and how loud it is: with the second stroke it is there and dies down towards the top; and from the moment they have their own view back it grows until she strikes.</summary>
    internal static readonly DragonCue Fire = new("rage-fire", Carries);
    internal static double FireLoud(double left) => left > RageCourse.Back + 1
        ? (0.72 - 0.25 * (10.2 - left)) * Soft(-10.2, -10.05, -left) * (1 - Soft(-8.25, -8, -left))
        : (0.11 + 0.89 * Math.Pow(Math.Clamp((RageCourse.Back - left) / 5.25, 0, 1), 1.7)) * Soft(-RageCourse.Back, -RageCourse.Back + 0.25, -left);

    /// <summary>One of her sounds: so many seconds before her blow, and until when at most. Her roar on the ground comes from the server, and her hands and feet are in her clip.</summary>
    /// <param name="Low">On the ground, and not from her.</param>
    private readonly record struct Heard(DragonCue Cue, double Left, double Loud, double Until = double.NegativeInfinity, bool Low = false);
    private static readonly Heard[] s_heard =
    [
        new(s_lands, 26, 0.50, Low: true), new(s_breath, 25.9, 0.55), new(s_tail, 25.28, 0.28, Low: true), new(s_breath, 24.38, 0.55), new(s_growl, 23.3, 0.50), new(s_tail, 22, 0.30, Low: true), new(s_growl, 21.4, 0.38, 19.4),
        new(s_tail, 21, 0.30, Low: true), new(s_gasp, 19.95, 0.50, 19.3), new(s_bursts, 19.3, 0.40, Low: true),
        // She winds herself up: her claws plough, she groans deeper with every pull, her wings rise, and she draws one last breath.
        new(s_lands, 17.02, 0.55, 14, true), new(s_groan1, 16.9, 0.30, 15.2), new(s_claws, 16.88, 0.50, Hush, true), new(s_claws, 16.6, 0.42, Hush, true), new(s_claws, 16.22, 0.30, Hush, true), new(s_claws, 15.74, 0.30, Hush, true),
        new(s_groan2, 15.5, 0.38, 13.9), new(s_skin, 15.3, 0.45), new(s_skin, 14.7, 0.45), new(s_groan3, 14, 0.48, Hush), new(s_skin, 14, 0.45), new(s_draws, 13.2, 0.50, Hush),
        // Both strokes of her wings, and her way up.
        new(s_bursts, 12, 0.75, Low: true), new(s_booms, 12, 0.80, Low: true), new(s_lands, 12, 0.60, 10.6, true), new(s_snarl, 11.8, 0.55), new(s_wings, 11.75, 0.70), new(s_wings, 10.45, 0.80), new(s_roar, 10.45, 0.60, 7.9),
        new(s_bursts, 10.4, 0.85), new(s_booms, 10.4, 0.90), new(s_lights, 10.4, 0.60), new(s_rushes, 9.9, 0.75, 7.6), new(s_skin, 8.3, 0.60), new(s_wings, 8.25, 0.45), new(s_tips, 7.35, 0.50, 5.9),
    ];
    internal static IReadOnlyList<DragonCue> Cues => [.. s_heard.Select(h => h.Cue).Distinct(), Fire];

    private readonly IFeltScreen _screen;
    private readonly EntityId _body;
    private readonly Led _heart = new(DragonKinds.RageHeart, Glows - 0.1, RageCourse.Begins - 9.4), _embers = new(DragonKinds.RageEmbers, Glows + 0.1, Springs, true), _breath = new(DragonKinds.RageBreath, 0, 3.6), _gathers = new(DragonKinds.RageGathers, 9, 13.72),
        _neck = new(DragonKinds.RageNeck, Glows - 0.1, Skin), _back = new(DragonKinds.RageBack, Glows - 0.1, Skin, true), _tail = new(DragonKinds.RageTail, Glows - 0.1, Skin, true),
        _ground = new(DragonKinds.RageGround, 0, RageCourse.Begins), _inwards = new(DragonKinds.RageInwards, 8.9, 13.8), _clouds = new(DragonKinds.RageClouds, Reddens, RageCourse.Begins + 0.3), _pillar = new(DragonKinds.RagePillar, RageCourse.Begins - 10.55, RageCourse.Begins - 8.4);
    /// <summary>Her left arm, forearm and foremost finger, and her right ones.</summary>
    private readonly Led[] _wings = [new(DragonKinds.RageArm, Glows - 0.1, Skin), new(DragonKinds.RageHand, Glows - 0.1, Skin), new(DragonKinds.RageFinger, Glows - 0.1, Skin, true), new(DragonKinds.RageArm, Glows - 0.1, Skin), new(DragonKinds.RageHand, Glows - 0.1, Skin), new(DragonKinds.RageFinger, Glows - 0.1, Skin, true)];
    private readonly bool[] _played = new bool[s_moments.Length];
    // The clock and the seven heights, reused by both looks on the ground.
    private readonly float[] _lies = new float[1 + DragonFeltWord.Bearings];
    private int _known;
    private double _ask;
    /// <summary>How many of her sounds have had their turn, and those that end before they are over.</summary>
    private int _heard;
    private readonly List<(SoundHandle Sound, double Until)> _sounds = [];
    private readonly WorldPosition _at;
    private readonly Vector3 _way;
    private float _hers = 1;
    private bool _less, _over, _seen, _springs;
    /// <summary>When she strikes, and when that was said last.</summary>
    private double _blow, _said, _drawn = double.NegativeInfinity;

    internal ChargeSeen(IFeltScreen screen, DragonFeltWord word, double now)
    {
        (_screen, _body, _at, _way) = (screen, word.Body, word.At, word.Way);
        _blow = now + word.Seconds;
        Hears(word, now);
    }

    private IEnumerable<Led> All => [_heart, _embers, _breath, _gathers, _neck, _back, _tail, _ground, _inwards, _clouds, _pillar, .. _wings];

    /// <summary>The second of her charge.</summary>
    internal double At(double now) => now - _blow + RageCourse.Begins;
    internal bool Over => _over;

    /// <summary>It is said again every second, and once more as she springs. The place may move a little while she turns; the clock is set by every word.</summary>
    internal void Hears(DragonFeltWord word, double now)
    {
        if (_over) return;
        if (word.Phase == DragonPhase.Over)
        {
            CallsOff();
            return;
        }
        // A repeated word that took longer to get here cannot put the clock back.
        var blow = now + word.Seconds;
        if (blow < _blow) _blow = blow;
        (_said, _less, _hers) = (now, word.Less, word.Size / DragonNumbers.MadeAt);
        _springs |= word.Phase == DragonPhase.Now;
    }

    private void Ground(double now)
    {
        // A cell may still be loading. A missing answer says nothing about the slope.
        if (now < _ask || _known == (1 << DragonFeltWord.Bearings) - 1) return;
        _ask = now + 0.25;
        for (var i = 0; i < DragonFeltWord.Bearings; i++)
        {
            if ((_known & (1 << i)) != 0) continue;
            var (sin, cos) = MathF.SinCos(MathF.Atan2(_way.X, _way.Z) + i * MathF.Tau / DragonFeltWord.Bearings);
            if (_screen.Ground(new(_at.X + sin * Wide, _at.Y, _at.Z + cos * Wide)) is not { } high || !double.IsFinite(high)) continue;
            _lies[i + 1] = Math.Clamp((float)(high - _at.Y), -4, 4);
            _known |= 1 << i;
        }
    }

    /// <summary>She is beaten, flies off or the hunt ends: nothing of it is left. What already flies burns out by itself.</summary>
    internal void CallsOff()
    {
        if (_over) return;
        _over = true;
        foreach (var led in All) Ends(led, all: true);
        foreach (var (sound, _) in _sounds) _screen.Quiet(sound);
        _sounds.Clear();
    }

    /// <summary>At every step of the player's game.</summary>
    /// <returns>False: nothing of it is left to do.</returns>
    internal bool Step(double now)
    {
        if (_over) return false;
        var at = At(now);
        // Nobody says anything any more: on the ground it is said again each second, and that she springs is said, too.
        if (at > RageCourse.Begins + 0.4 || !_springs && now - _said > Unsaid)
        {
            CallsOff();
            return false;
        }
        var steady = !_screen.Flashes;
        Quaternion lies = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(_way.X, _way.Z));
        Ground(now);
        // scorch.hlsl: above the length of the charge the same clock means a steady light.
        _lies[0] = (float)at + (steady ? 32 : 0);
        Leads(_ground, at, 1, _at, lies, _lies, Soft(2.6, 6, at) * float.Lerp(1, 0.12f, Soft(8.5, 9, at)) * (0.9f + (steady ? 0.08f : 0.2f * Beat(at))) * (at < Springs ? 1 : 3), 1);
        Leads(_inwards, at, 1, _at, lies, _lies, 1, 1);
        OnHer(at, now, steady);
        for (var i = 0; i < s_moments.Length; i++)
        {
            var moment = s_moments[i];
            if (_played[i] || at < moment.At || moment.Said && !_springs) continue;
            _played[i] = true;
            if (at > moment.At + Old || moment.Flash && (steady || _less)) continue;
            var from = _at;
            if (moment.OnHer)
            {
                if (_screen.Flying(_body, Slot.Chest) is not { } breast) continue;
                from = breast.At with { Y = breast.At.Y - 3 };
            }
            _screen.Show(moment.Look, from, moment.OnHer ? Quaternion.Identity : lies, 1, float.NaN, float.NaN, moment.Lasts, _less ? DiveSeen.Fewer : 1);
        }
        Sounds(RageCourse.Begins - at);
        return true;
    }

    private void Sounds(double left)
    {
        for (var i = _sounds.Count - 1; i >= 0; i--)
        {
            if (left > _sounds[i].Until + GoesOut) continue;
            _screen.Quiet(_sounds[i].Sound);
            _sounds.RemoveAt(i);
        }
        for (; _heard < s_heard.Length && left <= s_heard[_heard].Left; _heard++)
        {
            var one = s_heard[_heard];
            var grounded = one.Left > RageCourse.Springs;
            // Before the server has said that she springs nothing of her way up is heard; it is said in time, or not at all.
            if (!grounded && !_springs)
            {
                if (left > one.Left - Old) return;
                continue;
            }
            if (left < one.Left - Old || left <= one.Until + GoesOut) continue;
            var loud = one.Loud * (grounded && _screen.Here() is { } here ? 1 - Soft(HeardWell, HeardTo, here.DistanceTo(_at)) : 1);
            if (loud <= 0.01) continue;
            var sound = _screen.Starts(one.Cue, one.Low ? _at : _at with { Y = _at.Y + 3 + RageCourse.Up((float)(RageCourse.Springs - left)) }, loud);
            if (!sound.IsNone && double.IsFinite(one.Until)) _sounds.Add((sound, one.Until));
        }
    }

    /// <summary>Metres the ground trembles under whoever is near: while she roars, and more and more as she winds herself up.</summary>
    internal double Trembles(double now)
    {
        if (_over || _screen.Here() is not { } here) return 0;
        var at = At(now);
        var much = at is > Reddens and < 8.6 ? 0.012 : at is > 9 and < Springs ? 0.006 + 0.022 * Wound(at) : 0;
        // Both her hands strike the ground at once, before she winds herself up: harder than a step of hers.
        if (at is >= Falls and < Falls + 0.7) much = Math.Max(much, 0.10 * Math.Pow(1 - (at - Falls) / 0.7, 2));
        return much * (1 - Soft(20, 60, here.DistanceTo(_at)));
    }

    private void OnHer(double at, double now, bool steady)
    {
        if (_screen.Flying(_body, Slot.Chest) is not { } breast || _screen.Flying(_body, Slot.Pelvis) is not { } hips || _screen.Flying(_body, Slot.ArmL) is not { } left || _screen.Flying(_body, Slot.Block) is not { } right)
        {
            if (_seen && now > _drawn + Lost)
            {
                _seen = false;
                foreach (var led in All)
                    if (led != _ground && led != _inwards) Ends(led);
            }
            return;
        }
        (_seen, _drawn) = (true, now);
        var spine = Metres(hips.At, breast.At);
        var turn = Turns(spine, Vector3.Cross(Metres(right.At, left.At), spine));
        var left_ = RageCourse.Begins - at;
        var heart = Heart(at, steady);
        var wide = at < 13.98 ? float.Lerp(1, 0.5f, Soft(9, 10.6, at)) + 0.35f * Soft(12.3, 13.7, at) : 0.8f;
        Leads(_heart, at, heart, breast.At, turn, [heart, wide], MathF.Pow(heart, 1.3f) * (float.Lerp(1, 0.09f, Soft(8.4, 9, at)) + 0.5f * Soft(11.8, 13.6, at)));
        var embers = Soft(3, 6.6, at) * (1 - Soft(8.6, 9.4, at));
        Leads(_embers, at, embers, Middle(breast.At, hips.At), turn, [embers], 1);
        var gathers = 0.35f * Soft(9, 9.3, at) + 0.3f * Soft(10.5, 10.8, at) + 0.35f * Soft(12, 12.3, at);
        Leads(_gathers, at, gathers, breast.At, turn, [gathers], 1);
        if (at < _breath.To && _screen.Jaws(_body, out var mouth, out var way) == JawsSeen.Drawn)
        {
            var breath = Math.Max(Soft(0.05, 0.15, at) * (1 - Soft(0.55, 0.8, at)), Math.Max(Soft(1.55, 1.7, at) * (1 - Soft(2.1, 2.4, at)), 0.035f));
            Leads(_breath, at, breath, mouth, DiveSeen.Along(way), [breath], Math.Min(1, 0.25f + breath) * Soft(-0.4, 0.1, at));
        }
        else Ends(_breath);

        // The wave of light: how much stays, and where in its beat it is, in one number (shaders/rage.hlsl, kind 2).
        var quick = at is > 8.9 and < Holds;
        var beats = steady || at >= Holds ? 0.9f : (float)Math.Min(at % (quick ? 0.5 : 1), 0.99);
        var wave = (quick ? 512 : 0) + MathF.Floor(200 * Math.Min(Stays(at), 1)) + beats;
        var reach = Reach(at);
        Bone(_neck, breast.At, _screen.Flying(_body, Slot.Generic00)?.At, _screen.Flying(_body, Slot.Generic02)?.At);
        Bone(_back, breast.At, Middle(breast.At, hips.At), hips.At);
        Bone(_tail, hips.At, _screen.Flying(_body, Slot.Generic06)?.At, _screen.Flying(_body, Slot.Generic08)?.At);
        Wing(0, left.At, Slot.HandL, Slot.FootRL, Slot.HandPalmL);
        Wing(3, right.At, Slot.HandR, Slot.FootRR, Slot.HandPalmR);

        var over = (float)(breast.At.Y - _at.Y);
        var red = Soft(Reddens, Reddens + HuntFinale.SkyIn, at);
        var burns = Burns(left_, breast.Goes.Length());
        Leads(_clouds, at, 1, _at, Quaternion.Identity, [red, 0.15f + 0.85f * Soft(6, 14, at), over, left_ > 1 ? 0.45f * burns * Soft(60, 130, over) : 0, 50 * Soft(Clouds + 0.05, RageCourse.Begins - 6.2, at)], 1, 1);
        var pillar = Soft(-10.55, -10.3, -left_) * (1 - 0.8f * Soft(-9.4, -8.5, -left_));
        Leads(_pillar, at, _springs ? pillar : 0, breast.At, Quaternion.Identity, [pillar, breast.Goes.X, breast.Goes.Y, breast.Goes.Z], 1);

        void Bone(Led led, WorldPosition from, WorldPosition? through, WorldPosition? to)
        {
            if (through is not { } middle || to is not { } end)
            {
                Ends(led);
                return;
            }
            var (half, whole) = (Metres(from, middle) / _hers, Metres(from, end) / _hers);
            Leads(led, at, Stays(at) + 0.01f, from, turn, [wave, reach, half.X, half.Y, half.Z, whole.X, whole.Y, whole.Z], 1);
        }

        void Wing(int first, WorldPosition shoulder, Slot elbow, Slot finger, Slot tip)
        {
            var bends = _screen.Flying(_body, elbow)?.At;
            var on = _screen.Flying(_body, finger)?.At;
            WorldPosition? wrist = bends is { } arm && _screen.Turned(_body, elbow) is { } lies && Vector3.Transform(new(-Forearm * _hers, 0, 0), lies) is var down ? new(arm.X + down.X, arm.Y + down.Y, arm.Z + down.Z) : null;
            Bone(_wings[first], breast.At, shoulder, bends);
            if (bends is not { } starts)
            {
                Ends(_wings[first + 1]);
                Ends(_wings[first + 2]);
                return;
            }
            Bone(_wings[first + 1], starts, wrist is { } hand ? Middle(starts, hand) : null, wrist);
            Bone(_wings[first + 2], starts, on, _screen.Flying(_body, tip)?.At);
        }
    }

    /// <summary>It begins with its second and as soon as there is anything of it, goes along, and ends when its time is over.</summary>
    /// <param name="size">0: hers.</param>
    private void Leads(Led led, double at, float much, WorldPosition where, Quaternion turn, ReadOnlySpan<float> numbers, float shines, float size = 0)
    {
        if (at < led.From || at >= led.To || much <= 0.002f || led.Fewer && _less)
        {
            Ends(led);
            return;
        }
        if (led.Handle.IsNone)
        {
            (led.Handle, led.Shines) = (_screen.Begins(led.Look, where, turn, size > 0 ? size : _hers, numbers, shines), shines);
            return;
        }
        _screen.Moves(led.Handle, where, turn);
        _screen.Tells(led.Handle, numbers);
        if (Math.Abs(shines - led.Shines) < 0.01f) return;
        led.Shines = shines;
        _screen.Shines(led.Handle, shines);
    }

    /// <summary>The heart and the light along her bones are sprites that last a minute: only stopped they would hang in the air where she was then. What flies off her burns out by itself.</summary>
    /// <param name="all">Nothing comes of it any more: then the ground and the clouds over it, which outlast her blow, don't stay either.</param>
    private void Ends(Led led, bool all = false)
    {
        if (!led.Handle.IsNone)
        {
            if (led == _heart || led == _neck || led == _back || led == _tail || _wings.Contains(led) || all && (led == _ground || led == _clouds)) _screen.Gone(led.Handle);
            else _screen.Stops(led.Handle);
        }
        led.Handle = VfxHandle.None;
    }

    /// <summary>Softly from one to the next.</summary>
    private static float Keys((double At, float Is)[] keys, double at)
    {
        for (var i = 1; i < keys.Length; i++)
            if (at < keys[i].At) return float.Lerp(keys[i - 1].Is, keys[i].Is, Soft(keys[i - 1].At, keys[i].At, at));
        return keys[^1].Is;
    }

    private static float Soft(double from, double to, double at)
    {
        var u = (float)Math.Clamp((at - from) / (to - from), 0, 1);
        return u * u * (3 - 2 * u);
    }

    private static Vector3 Metres(WorldPosition from, WorldPosition to) => new((float)(to.X - from.X), (float)(to.Y - from.Y), (float)(to.Z - from.Z));
    private static WorldPosition Middle(WorldPosition a, WorldPosition b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);

    /// <summary>Forward along the one, and up as far as that goes along the other: also as she stands straight up in the air.</summary>
    internal static Quaternion Turns(Vector3 ahead, Vector3 up)
    {
        var z = ahead.LengthSquared() > 1e-6f ? Vector3.Normalize(ahead) : Vector3.UnitZ;
        var x = Vector3.Cross(up, z);
        x = x.LengthSquared() > 1e-6f ? Vector3.Normalize(x) : Vector3.Normalize(Vector3.Cross(Math.Abs(z.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, z));
        var y = Vector3.Cross(z, x);
        return Quaternion.CreateFromRotationMatrix(new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));
    }
}
