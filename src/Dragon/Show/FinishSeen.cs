// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The end of a beaten dragon on one player's screen (out/dragon/finish/SCENE.md; <see cref="FinishScene"/>): the last fire in her throat, how it gathers and rises between her teeth, how it bursts out at the blow, the spark that runs from her
/// breast back to her throat and goes out there, her breath over the ground, the embers that burn down before her jaws, the dust as her wings fall, the last thread of smoke, and every sound of it. The looks are "dragon-finish-…" in blocks/dragon.vfx.json (shaders/finish.hlsl), the
/// sounds "finish-…" in art/sound/cues.py. Everybody near her sees it; the camera and what goes through the view are not here (<see cref="FinishShots"/>, <see cref="FinishFelt"/>).
/// It goes by its own clock from the second it was given, for the clips do so too: whoever comes late sees the rest of it, and what is over stays over.
/// </summary>
internal sealed class FinishSeen
{
    // ---- its seconds, from the first picture of her clip. Those the clip's own table knows are read from there.
    /// <summary>Her heavy breath goes out over the ground; the spear is in her, and her fire bursts out; her right wing hits the ground, her breast sinks onto it (<see cref="FinishFelt"/>), and her left wing follows.</summary>
    internal static readonly double Breathes = Moment("breathesOut", 1.62), Blow = FinishTimes.Blow, Right = Moment("rightHandStrikes", 5.9), Sinks = Moment("breastSinks", 5.92), Left = Moment("leftHandStrikes", 6.16);
    /// <summary>They step onto her: a boot on her jaw, and the other on her cheek (art/dragon/finisher.py).</summary>
    internal static readonly double OnJaw = Blow - 1.81, OnCheek = Blow - 1.35;
    /// <summary>The spark leaves her breast, and is in her throat: there it smokes, with her last breath.</summary>
    internal static readonly double Runs = Blow + 0.5, Smokes = Left + 0.39;
    /// <summary>The cut to the picture with all of her in it (<see cref="FinishShots"/>).</summary>
    internal static readonly double Wide = Blow + 0.57;
    /// <summary>The last of the smoke has left her.</summary>
    internal static readonly double Over = Smokes + 3;

    /// <summary>How much fire there is between her jaws: an ember that breathes with her, then all that is left of it, up to the blow, and one last glow as the spark gets there.</summary>
    private static readonly (double At, float Much)[] s_jaws =
    [
        (0, 0.12f), (0.55, 0.2f), (Breathes - 0.17, 0.14f), (Breathes + 0.2, 0.36f), (Breathes + 1, 0.2f), (Blow - 0.2, 1.25f), (Blow, Most), (Blow + 0.25, 0.6f), (Right - 0.05, 0.1f), (Smokes, 0.32f), (Smokes + 0.7, 0),
    ];
    /// <summary>How much of her rage glows in her skin once more: the server shows it with her second look (<see cref="DragonGlow"/>).</summary>
    private static readonly (double At, float Much)[] s_glow =
        [(0, 0.03f), (0.6, 0.2f), (Breathes + 0.1, 0.3f), (Breathes + 1, 0.22f), (Blow - 0.15, 0.62f), (Blow, 1), (Blow + 0.5, 0.5f), (Smokes + 0.2, 0)];
    private static readonly (double At, float Much)[] s_spark = [(Runs, 0), (Runs + 0.3, 1), (Smokes - 0.1, 0.9f), (Smokes + 0.2, 0)], s_smoke = [(Smokes - 0.12, 0), (Smokes, 1), (Smokes + 1.6, 0.8f), (Over, 0)];
    /// <summary>What burst out of her lies on the ground before her jaws and burns down: at night the last light on her and on whoever stands there.</summary>
    private static readonly (double At, float Much)[] s_embers = [(Blow + 0.07, 0), (Blow + 0.47, 1), (FinishTimes.Ends - 1.4, 1), (FinishTimes.Ends, 0.6f), (Over, 0)];
    /// <summary>The light of the film at night: weak while the picture is near her, stronger as all of her is in it, and gone soon after their own view is back.</summary>
    private static readonly (double At, float Much)[] s_lamp =
        [(0, 1), (Wide - 0.01, 1), (Wide, 3.5f), (FinishTimes.Ends - 1.1, 3.5f), (FinishTimes.Ends, 1.5f), (FinishTimes.Ends + 0.7, 0)];
    private const float Most = 1.6f;

    /// <summary>How much of her rage glows in her skin at that second of the scene, 0 to 1. For the server.</summary>
    internal static float Glow(double at) => Of(s_glow, at);
    /// <summary>The same as orders to her skin, which fades by itself: how much is next, and in how many seconds it is reached. After the last one it stays there.</summary>
    internal static (float Much, double Within) GlowsTo(double at)
    {
        foreach (var (when, much) in s_glow)
            if (at < when) return (much, when - at);
        return (s_glow[^1].Much, 0);
    }
    /// <summary>And how much fire is between her jaws, 0 to 1.6.</summary>
    internal static float Jaws(double at) => Of(s_jaws, at);

    // ---- where, at the size of the fight, in metres
    /// <summary>From the joint of her head as the game turns it to the frame these looks are made in: x to her right, y up out of her skull, z ahead to her nose. Always the same one (out/dragon/finish/looks/tools/frame.py).</summary>
    private static readonly Quaternion s_head = Quaternion.Normalize(new(-0.0363f, -0.7062f, -0.0363f, 0.7062f));
    /// <summary>In that frame, the back of her throat.</summary>
    private static readonly Vector3 s_throat = new(0, -0.54f, 0.25f);
    /// <summary>By the way she lies (z from her breast to her head, x to the right of it): where the spear goes in, from the upper end of her neck; how far the spark is from the bones, under the skin that is seen, at her breast; and the light of the film, from
    /// her head: near by, and as all of her is in the picture. And the embers, from her head as it is thrown by the blow: on the ground before her jaws.</summary>
    private static readonly Vector3 s_wound = new(-0.13f, 0.34f, -0.06f), s_skin = new(-0.32f, -0.25f, 0.13f), s_lampNear = new(-2.54f, 3.41f, 3.75f), s_lampWide = new(-5.9f, 7.71f, 4.3f), s_before = new(-0.84f, 0, 1.96f);
    /// <summary>Her wrist has no slot: it is so far down her forearm, whose slot points back to the elbow on both sides. Her wings throw up the dust of their blow three quarters of the way out to it.</summary>
    private const float Forearm = 3.34f, Outward = 0.75f;
    /// <summary>Her head lies so high over the ground, where nobody can tell it.</summary>
    private const float HeadLies = 0.78f;
    /// <summary>What is left by day of the light of the embers.</summary>
    private const float ByDay = 0.3f;
    private static readonly Slot[] s_neck = [Slot.Chest, Slot.Generic04, Slot.Generic00, Slot.Generic03, Slot.Generic02];

    // ---- its sounds (art/sound/cues.py): each begins so long before its moment that it is loudest there
    private const double Reach = 150;
    internal static readonly DragonCue Fire = new("finish-fire", Reach);
    private static readonly DragonCue s_step = new("finish-steps", Reach);
    private static readonly (DragonCue Cue, double At)[] s_heard = [.. new (DragonCue Cue, double At)[]
    {
        (new("finish-wakes", Reach), 0.25), (new("finish-breath", Reach), Breathes - 0.02), (s_step, OnJaw - 0.04), (s_step, OnCheek - 0.04), (new("finish-gathers", Reach), Blow - 1.86), (new("finish-spear", Reach), Blow - 0.22), (new("finish-enters", Reach), Blow - 0.18),
        (new("finish-crack", Reach), Blow - 0.04), (new("finish-bursts", Reach), Blow - 0.26), (new("finish-calls", Reach), Blow + 0.17), (new("finish-wings", Reach), Right - 0.77), (new("finish-far", Reach), Right - 0.08), (new("finish-near", Reach), Left - 0.05), (new("finish-out", Reach), Smokes - 0.05),
    }.OrderBy(h => h.At)];
    internal static IEnumerable<DragonCue> Cues => [.. s_heard.Select(h => h.Cue).Distinct(), Fire];

    /// <summary>One moment that is so long ago isn't made up for. And so long without her on this screen what burns on her goes out.</summary>
    private const double Old = 0.5, Lost = 0.5;
    /// <summary>What is left of the light at the blow for whoever wants no flashes, or where the server shows less; and of the fire before it.</summary>
    private const float Dimmed = 0.35f, Softer = 0.6f, Fewer = 0.5f;
    private const double LampIn = 0.4;

    /// <summary>What goes with her as long as there is something of it.</summary>
    private sealed class Worn(string look)
    {
        internal readonly string Look = look;
        internal VfxHandle Handle;
        internal float Shines = float.NaN;
    }

    private readonly IFeltScreen _screen;
    private readonly EntityId _body;
    private readonly float _hers;
    private readonly bool _less;
    /// <summary>The second here in which her clip began.</summary>
    private readonly double _zero;
    private readonly Worn _jaws = new(DragonKinds.FinishJaws), _spark = new(DragonKinds.FinishRuns), _smoke = new(DragonKinds.FinishSmoke), _embers = new(DragonKinds.FinishEmbers), _lamp = new(DragonKinds.FinishLamp);
    /// <summary>Where the embers fell. They stay there, whatever her head does.</summary>
    private WorldPosition? _fell;
    /// <summary>What burst out of her, and when its last piece is gone.</summary>
    private readonly List<(VfxHandle Look, double Until)> _bursts = [];
    private readonly HashSet<int> _done = [];
    private double _drawn = double.NegativeInfinity;
    private SoundHandle _burns;
    private float _loud;
    private int _heard;
    private bool _struck, _over;
    /// <summary>How much of the film's light is there, 0 to 1: it neither comes nor goes from one picture to the next. And when that was last asked.</summary>
    private float _filmed;
    private double _stepped = double.NaN;

    /// <param name="size">Hers: 1 is that of the fight.</param>
    /// <param name="less">This server shows less of its effects.</param>
    /// <param name="at">The second of the scene it is; below 0: it begins in so many.</param>
    internal FinishSeen(IFeltScreen screen, EntityId her, float size, bool less, double at, double now) =>
        (_screen, _body, _hers, _less, _zero) = (screen, her, size, less, now - at);

    /// <summary>The picture on this screen is the film's: at night a weak light of ours shows her and whoever stands before her. Everybody else sees her as the night has her.</summary>
    internal bool Filmed { get; set; }

    /// <summary>The spear strikes home now: nothing calls it off any more.</summary>
    internal void Struck() => _struck = true;

    /// <summary>The blow doesn't come: what glows in her goes, and nothing more begins. Once it has fallen she burns out as she would have.</summary>
    internal void CallsOff()
    {
        if (!_struck) Stops();
    }

    /// <summary>The mod goes, or the world does.</summary>
    internal void Stops()
    {
        Out();
        foreach (var (look, _) in _bursts) _screen.Stops(look);
        _bursts.Clear();
        _over = true;
    }

    /// <summary>At every step of the player's game.</summary>
    /// <returns>False: nothing of it is left to do.</returns>
    internal bool Step(double now)
    {
        if (_over) return false;
        var t = now - _zero;
        for (var i = _bursts.Count - 1; i >= 0; i--)
        {
            if (now < _bursts[i].Until) continue;
            _screen.Stops(_bursts[i].Look);
            _bursts.RemoveAt(i);
        }
        if (t < 0) return true;
        if (t > Over + 0.2)
        {
            Stops();
            return false;
        }
        if (_screen.Flying(_body, Slot.Head) is not { } head || _screen.Turned(_body, Slot.Head) is not { } joint || _screen.Flying(_body, Slot.Chest) is not { } breast)
        {
            if (now > _drawn + Lost) Out();
            return true;
        }
        _drawn = now;
        var turn = Quaternion.Normalize(joint * s_head);
        var along = Metres(breast.At, head.At);
        var lies = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(along.X, along.Z));
        var high = High(head.At);
        Sounds(t, head.At);

        // The numbers of a look are its own metres, the size it is played at is hers.
        var fire = Of(s_jaws, t);
        Wears(_jaws, fire, MathF.Pow(fire, 1.4f) * (_less || !_screen.Flashes ? Softer : 1), head.At, turn, [fire, 0, 0, 0, 0, 0, 0, high]);
        Burns(fire / Most, head.At);
        var spark = Of(s_spark, t);
        if (spark > 0 && Spark(t, head.At, turn, lies) is { } runs) Wears(_spark, spark, spark, runs, Quaternion.Identity, [spark]);
        else Ends(_spark);
        var smoke = Of(s_smoke, t);
        Wears(_smoke, smoke, 1, head.At, turn, [smoke, 0, 0, 0, 0, 0, 0, high]);
        if (_struck && Now(4, t, Blow + 0.15))
        {
            var before = Moved(head.At, Vector3.Transform(s_before * _hers, lies));
            _fell = before with { Y = Ground(before, head.At, high) + 0.1 * _hers };
        }
        if (_fell is { } fell)
        {
            var embers = Of(s_embers, t);
            Wears(_embers, embers, embers * (ByDay + (1 - ByDay) * Night(_screen.Day)) * (_less ? Softer : 1), fell, Quaternion.Identity, [1, 0, 0, 0, 0, 0, 0, 0.1f]);
        }
        var passed = double.IsNaN(_stepped) ? 0 : (float)((now - _stepped) / LampIn);
        (_stepped, _filmed) = (now, Math.Clamp(_filmed + (Filmed ? passed : -passed), 0, 1));
        var lamp = _filmed * Of(s_lamp, t) * Night(_screen.Day);
        Wears(_lamp, lamp, lamp, Moved(head.At, Vector3.Transform((t < Wide ? s_lampNear : s_lampWide) * _hers, lies)), Quaternion.Identity, []);

        if (Now(0, t, Breathes)) _screen.Show(DragonKinds.FinishBreath, head.At, turn, _hers, 1, high, null, _less ? Fewer : 1);
        if (_struck && Now(1, t, Blow))
        {
            var bright = _less || !_screen.Flashes ? Dimmed : 1;
            Bursts(DragonKinds.FinishBursts, head.At, turn, [1, 0, 0, 0, 0, 0, 0, high], bright, now + 4);
            if (_screen.Flying(_body, Slot.Generic02) is { } nape)
            {
                var wound = Moved(nape.At, Vector3.Transform(s_wound * _hers, lies));
                Bursts(DragonKinds.FinishCracks, wound, Quaternion.Identity, [1, 0, 0, 0, 0, 0, 0, High(wound)], bright, now + 3);
            }
        }
        if (Now(2, t, Right)) Wing(Slot.Block, Slot.HandR, head.At, high);
        if (Now(3, t, Left)) Wing(Slot.ArmL, Slot.HandL, head.At, high);
        return true;
    }

    /// <summary>This one is due, for the first and only time.</summary>
    private bool Now(int which, double t, double at) => t >= at && _done.Add(which) && t < at + Old;

    /// <summary>How much darker than by day it is, 0 to 1: at dusk half.</summary>
    internal static float Night(float day) => 1 - DragonFlight.Soft(Math.Clamp((day - 0.05f) / 0.5f, 0, 1));

    private void Sounds(double t, WorldPosition from)
    {
        for (; _heard < s_heard.Length && t >= s_heard[_heard].At; _heard++)
            if (t < s_heard[_heard].At + Old / 2) _screen.Sounds(s_heard[_heard].Cue, from, 1);
    }

    /// <summary>The flames between her teeth are heard as loud as they are.</summary>
    private void Burns(float much, WorldPosition from)
    {
        if (much < 0.02f)
        {
            if (_burns != SoundHandle.None) _screen.Quiet(_burns);
            _burns = SoundHandle.None;
        }
        else if (_burns == SoundHandle.None) (_burns, _loud) = (_screen.Loops(Fire, _body, much), much);
        else if (Math.Abs(much - _loud) >= 0.02f) _screen.Louder(_burns, _loud = much);
    }

    /// <summary>Where the spark is on its way from her breast up her neck into her throat. At first it is under the skin that whoever stands before her sees, and gets to the middle of her on the way.</summary>
    private WorldPosition? Spark(double t, WorldPosition head, Quaternion turn, Quaternion lies)
    {
        var way = (float)Math.Clamp((t - Runs) / (Smokes - Runs), 0, 1) * s_neck.Length;
        var i = Math.Min((int)way, s_neck.Length - 1);
        if (_screen.Flying(_body, s_neck[i]) is not { } from) return null;
        WorldPosition to;
        if (i == s_neck.Length - 1) to = Moved(head, Vector3.Transform(s_throat * _hers, turn));
        else if (_screen.Flying(_body, s_neck[i + 1]) is { } next) to = next.At;
        else return null;
        return Moved(from.At, Metres(from.At, to) * (way - i) + Vector3.Transform(s_skin * _hers, lies) * (1 - way / s_neck.Length));
    }

    /// <summary>One wing comes down: low dust to both sides of it, clods, and embers out of the grass. No more than that, and none of the blows of the fight: her fall is what is to be seen.</summary>
    private void Wing(Slot shoulder, Slot elbow, WorldPosition head, float high)
    {
        if (_screen.Flying(_body, shoulder) is not { } from || _screen.Flying(_body, elbow) is not { } bends || _screen.Turned(_body, elbow) is not { } turned) return;
        var wrist = Metres(from.At, bends.At) + Vector3.Transform(new(-Forearm * _hers, 0, 0), turned);
        var at = Moved(from.At, wrist * Outward);
        at = at with { Y = Ground(at, head, high) };
        var way = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(wrist.X, wrist.Z));
        _screen.Show(DragonKinds.FinishFalls, at, way, _hers, float.NaN, float.NaN, null, _less ? Fewer : 1);
    }

    /// <summary>How far under that place the ground is, in the metres of a look that is as large as she is.</summary>
    private float High(WorldPosition at) => _screen.Ground(at) is { } ground ? (float)Math.Clamp((at.Y - ground) / _hers, 0.05, 4) : HeadLies;
    private double Ground(WorldPosition at, WorldPosition head, float high) => _screen.Ground(at with { Y = Math.Max(at.Y, head.Y) }) ?? head.Y - high * _hers;

    private void Bursts(string look, WorldPosition at, Quaternion turn, ReadOnlySpan<float> numbers, float bright, double until)
    {
        var began = _screen.Begins(look, at, turn, _hers, numbers, bright);
        if (!began.IsNone) _bursts.Add((began, until));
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
        if (numbers.Length > 0) _screen.Tells(worn.Handle, numbers);
        if (Math.Abs(shines - worn.Shines) < 0.01f) return;
        worn.Shines = shines;
        _screen.Shines(worn.Handle, shines);
    }

    private void Ends(Worn worn)
    {
        if (!worn.Handle.IsNone) _screen.Stops(worn.Handle);
        worn.Handle = VfxHandle.None;
    }

    /// <summary>Nothing burns on her any more. What already flies burns out by itself.</summary>
    private void Out()
    {
        foreach (var worn in (Worn[])[_jaws, _spark, _smoke, _embers, _lamp]) Ends(worn);
        if (_burns != SoundHandle.None) _screen.Quiet(_burns);
        _burns = SoundHandle.None;
    }

    private static double Moment(string what, double otherwise) => HuntClips.Slain is null ? otherwise : DragonTables.Moment(HuntClips.SlainName, what);

    /// <summary>Softly from one row to the next.</summary>
    private static float Of((double At, float Much)[] rows, double at)
    {
        if (at <= rows[0].At) return rows[0].Much;
        for (var i = 1; i < rows.Length; i++)
            if (at < rows[i].At)
            {
                var u = (float)((at - rows[i - 1].At) / (rows[i].At - rows[i - 1].At));
                return rows[i - 1].Much + (rows[i].Much - rows[i - 1].Much) * u * u * (3 - 2 * u);
            }
        return rows[^1].Much;
    }

    private static Vector3 Metres(WorldPosition from, WorldPosition to) => new((float)(to.X - from.X), (float)(to.Y - from.Y), (float)(to.Z - from.Z));
    private static WorldPosition Moved(WorldPosition from, Vector3 by) => new(from.X + by.X, from.Y + by.Y, from.Z + by.Z);
}
