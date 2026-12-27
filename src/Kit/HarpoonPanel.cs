// SPDX-License-Identifier: MIT
// Whoever stands at a harpoon, on their own game: the view over their shoulder and their keys; what is on the screen besides is in HarpoonMarks.cs. And for everybody else the word over a harpoon that is free.
#pragma warning disable KILNX033
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the keys of whoever stands at a harpoon do there.</summary>
internal enum HarpoonKey : byte { None, Shoots, LetsGo, KeepInteractUp }

/// <summary>
/// The keys at a harpoon, step by step. One that was down as they came there counts only once it has been let go of: it is the one with which they took hold of it.
/// </summary>
internal sealed class HarpoonKeys
{
    private bool _there, _attack, _interact, _dodge, _keeps;

    // A tick without the view (including a menu) is not a physical button-up sample.
    internal void Away(bool stillThere)
    {
        _there &= stillThere;
        _attack = _dodge = true;
    }

    /// <param name="there">They stand at one.</param>
    /// <param name="loaded">A bolt lies in it.</param>
    internal HarpoonKey Step(bool there, bool loaded, bool attack, bool interact, bool dodge)
    {
        var (shoots, off) = (_there && attack && !_attack && loaded, _there && (interact && !_interact || dodge && !_dodge));
        // The game's prompt may come back while this very press is still down.
        _keeps = interact && (there || _there || _keeps);
        (_there, _attack, _interact, _dodge) = (there, attack, interact, dodge);
        if (!there) return _keeps ? HarpoonKey.KeepInteractUp : HarpoonKey.None;
        return off ? HarpoonKey.LetsGo : shoots ? HarpoonKey.Shoots : HarpoonKey.None;
    }
}

/// <param name="says">A line for the log.</param>
internal sealed class HarpoonPanel(KeyLearner keys, Action<string>? says = null)
{
    /// <summary>The word over a free one is there from so near on, and goes where the game's own prompt is; and it stands so high over the place the harpoon turns about. Metres.</summary>
    internal const double SignsWithin = 60, PromptWithin = 3;
    internal const float SignOver = 1.5f;
    /// <summary>So long after they let go nobody waits for the server to know of it.</summary>
    private const double LeavesFor = 1;
    /// <summary>The kick of a shot: back, and a little up; metres and seconds.</summary>
    private static readonly Vector3 s_kick = new(0, 0.015f, -0.09f);
    private const double KickRises = 0.035, KickFalls = 0.3;
    private static readonly Color s_sign = Color.FromRgba(0xffc27a_ff);
    private static readonly GameHudPart[] s_away = [GameHudPart.Hotbar, GameHudPart.Multitool, GameHudPart.Crosshair];

    private HarpoonModel _model = new();
    private readonly HarpoonPainter _painter = new(static (k, args) => Texts.Local(k, args));
    private readonly WildPen _pen = new();
    private readonly HarpoonKeys _pressed = new();
    private readonly Dictionary<GameHudPart, IDisposable> _hidden = [];
    private double _left = double.NegativeInfinity;
    /// <summary>The body is attached to this thrower and the view over its shoulder has been asked for.</summary>
    private volatile bool _sees;
    private volatile HarpoonUse? _use;
    private bool _kick;
    private readonly Lock _tells = new();
    private HarpoonReply? _came;
    private bool _clear;
    private IReadOnlyList<DownSign> _signs = [];
    private bool _attached;

    internal void Attach()
    {
        _attached = true;
        HarpoonsSeen.Eyes = Looks;
        HarpoonWords.Answered += Answered;
        Ui.Frame += Draw;
        Network.Disconnected += Left;
    }

    internal void Detach()
    {
        if (!_attached) return;
        _attached = false;
        Ui.Frame -= Draw;
        HarpoonWords.Answered -= Answered;
        HarpoonsSeen.Eyes = null;
        Network.Disconnected -= Left;
        Forget();
    }

    // There may be no client tick in the menu to restore the hotbar.
    private void Left(NetPeer server) => Forget();

    /// <summary>Another server, or none.</summary>
    internal void Forget()
    {
        HarpoonsSeen.Forgets();
        _left = double.NegativeInfinity;
        (_sees, _kick) = (false, false);
        _pressed.Step(false, false, false, false, false);
        lock (_tells) (_came, _clear) = (null, true);
        Ends(HarpoonsSeen.Now);
        DragonShows.Sees(null);
        Hides(false);
    }

    /// <summary>The one they stand at, and haven't just let go of.</summary>
    private ChainPicture? Own => HarpoonsSeen.Now - Volatile.Read(ref _left) >= LeavesFor ? HarpoonsSeen.Own : null;

    /// <summary>The eye of the picture that is on the screen: where it is, how it is turned, and how many degrees high the picture is.</summary>
    private static (WorldPosition At, Quaternion Turn, double Degrees, float Aspect)? Eye()
    {
        if (Capabilities.Is("camera.rendered_snapshot") && Camera.GetVisual() is { Ok: true, Snapshot: { } picture }) return (picture.Pose.Position, picture.Pose.Rotation, picture.FieldOfViewDegrees, picture.AspectRatio);
        return Render.CameraAvailable && Render.Camera is { Valid: true } eye ? (eye.Position, eye.Rotation, eye.FovY * 180 / Math.PI, eye.Aspect) : null;
    }

    /// <summary>The way it looks.</summary>
    private static Vector3? Looks() => Eye() is { } eye ? Vector3.Transform(Vector3.UnitZ, eye.Turn) : null;

    internal static bool Playing(GameScreen screen) => !screen.PopupOpen && !HorseHudPanel.StepsAside(screen) && !FilmBars.Skips;

    /// <summary>One step of their game, with the keys in it: those that belong to the harpoon the game doesn't get.</summary>
    internal void Keys(ref GameInputSample sample)
    {
        var (own, now) = (HarpoonsSeen.Any && Playing(Ui.Screens.Current) ? Own : null, HarpoonsSeen.Now);
        var view = own?.Now(now);
        var does = _pressed.Step(view is not null, view is { Does: ThrowerDoes.Loaded } && !own!.Waits(now), sample.IsHeld(GameAction.PrimaryAttack), sample.IsHeld(GameAction.Interact), sample.IsHeld(GameAction.Dodge));
        if (does == HarpoonKey.KeepInteractUp) sample.Release(GameAction.Interact);
        if (own is null || view is not { } stands) return;
        foreach (var action in (ReadOnlySpan<GameAction>)[GameAction.PrimaryAttack, GameAction.SecondaryAttack, GameAction.Block, GameAction.Interact, GameAction.Dodge]) sample.Release(action);
        if (does == HarpoonKey.LetsGo)
        {
            Volatile.Write(ref _left, now);
            HarpoonWords.Say(new(null));
        }
        else if (does == HarpoonKey.Shoots && (Looks() ?? _use?.Last(stands.Index, now)) is { } looks)
        {
            HarpoonWords.Say(new(looks));
            own.Shoots(looks, now);
            _kick = true; // Camera.Kick belongs to the client tick, not the input writer.
        }
    }

    /// <summary>One step of the world on their screen. The view over their shoulder is asked for once, as soon as their body is where it hangs; where that never comes to be the game's own view stays, and one aims with that.</summary>
    internal void Step()
    {
        var (own, now) = (HarpoonsSeen.Any && Client.HasLocalPlayer && Playing(Ui.Screens.Current) ? Own : null, HarpoonsSeen.Now);
        Hides(own is not null);
        if (own?.Now(now) is not { } view)
        {
            (_sees, _kick) = (false, false);
            var stillThere = HarpoonsSeen.Own is not null;
            if (!stillThere) Volatile.Write(ref _left, double.NegativeInfinity);
            _pressed.Away(stillThere);
            Ends(now);
            DragonShows.Sees(null);
            return;
        }
        if (_use?.Index != view.Index) Ends(now);
        _use ??= new(view.Index, now);
        // A busy snapshot is not a release. Keep the last aim until another frame arrives.
        if (Looks() is { } looks) own.Looks(looks);
        _sees = HarpoonsSeen.IsFastened(view.Top);
        DragonShows.Sees(_sees ? HarpoonsSeen.Sees : null);
        if (_kick)
        {
            _kick = false;
            if (_sees) DragonShows.Kicks(s_kick, KickRises, KickFalls);
        }
    }

    private void Ends(double now)
    {
        if (_use is not { } use) return;
        _use = null;
        says?.Invoke("The hunt: " + use.Line(now));
    }

    /// <summary>What has become of their shot, wherever they are by now.</summary>
    private void Answered(HarpoonReply reply)
    {
        lock (_tells) _came = reply;
    }

    private void Hides(bool away)
    {
        foreach (var part in s_away)
        {
            if (away == _hidden.ContainsKey(part)) continue;
            if (!away)
            {
                _hidden.Remove(part, out var held);
                held!.Dispose();
                continue;
            }
            try { if (Ui.GameHud.PartsAvailable) _hidden[part] = Ui.GameHud.Hide(part); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }  // it stays, and is only in the way
        }
    }

    /// <summary>The words over those that somebody could take now.</summary>
    internal static IReadOnlyList<DownSign> Signs(IEnumerable<HarpoonView?> all, WorldPosition eye) =>
        [.. all.Where(one => one is { Taken: false, Does: ThrowerDoes.Stands or ThrowerDoes.Loaded } it && it.Pivot.DistanceTo(eye) <= SignsWithin)
            .Select(static one => new DownSign("harpoon/sign", s_sign, one!.Value.Pivot with { Y = one.Value.Pivot.Y + SignOver }, PromptWithin))];

    // On the thread that draws.
    private void Draw(UiDraw ui)
    {
        if (ui.Height <= 0 || ui.Width <= 0) return;
        lock (_tells)
        {
            if (_clear)
            {
                (_model, _signs, _clear) = (new(), [], false);
            }
            if (_came is { } reply) _model.Says(reply.Came, reply.Metres);
            _came = null;
        }
        if (!HarpoonsSeen.Any && _model is { Alpha: <= 0, Signs: <= 0, Word: null }) return;
        var (now, shown) = (HarpoonsSeen.Now, Playing(Ui.Screens.Current));
        var own = shown ? Own : null;
        var view = own?.Now(now);
        if (!shown)
        {
            // No fading marks on top of chat, the map, a menu or a film.
            _model.Step(null, 0, false, null, null, false, ui.DeltaSeconds);
            return;
        }
        var eye = Eye();
        HarpoonLead? lead = null;
        WorldPosition? glint = null;
        if (view is { } its && eye is { } sees)
        {
            var looks = Vector3.Transform(Vector3.UnitZ, sees.Turn);
            if (_use is { } use && use.Index == its.Index) use.Sees(looks, _sees, now);
            if (HarpoonsSeen.Her(its) is { } her) lead = HarpoonLead.Of(looks, her.At, her.Turn, her.Goes);
            if (lead is { Reach: HarpoonReach.Holds } && !own!.Waits(now)) glint = HarpoonsSeen.Glint(its, looks);
        }
        var signs = own is null && HarpoonsSeen.Any && Render.Camera is { Valid: true } at ? Signs(HarpoonsSeen.All.Select(one => one.Now(now)), at.Pivot) : [];
        if (signs.Count > 0) _signs = signs;
        _model.Step(view, own?.Seconds(now).Does ?? 0, own?.Waits(now) == true, lead, glint, signs.Count > 0, ui.DeltaSeconds);
        var unit = ui.Height / 1080f;
        var (pen, wide) = (_pen.On(ui, 0, 0, unit), ui.Width / unit);
        if (_model.Alpha > 0 && view is { } stands)
        {
            if (eye is { } from)
            {
                (Vector2 At, bool Inside) On(Vector3 way, float radius = 0) => HarpoonLead.On(from.Turn, from.Degrees, way, wide, from.Aspect, radius);
                Vector3 To(WorldPosition there) => new((float)(there.X - from.At.X), (float)(there.Y - from.At.Y), (float)(there.Z - from.At.Z));
                if (glint is not null && _model.Holds > 0 && _model.Loaded > 0 && On(To(_model.On)) is (var on, true)) _painter.Glint(pen, _model, on.X, on.Y);
                // Aimed at with the middle: it is a way to look and no place.
                if (lead is { Looks: { } aims } to)
                {
                    var radius = HarpoonPainter.Ring(to.Metres, from.Degrees);
                    _painter.Lead(pen, _model, On(aims, radius), On(To(new(stands.Pivot.X + to.Her.X, stands.Pivot.Y + to.Her.Y, stands.Pivot.Z + to.Her.Z))) is (var she, true) ? she : null, radius, wide / 2);
                }
            }
            // Exactly in the middle, for that is where their look goes.
            _painter.Middle(pen, _model, wide / 2, 540);
            _painter.Keys(pen, _model, wide / 2, 1080 - HarpoonPainter.KeysFromBottom, action => RideKeyNames.Of(keys, action));
        }
        // Also when they stand at it no more: a blow may have thrown them off while the bolt was on its way.
        _painter.Word(pen, _model, wide / 2, 540);
        if (own is null && _model.Signs > 0) DownSigns.Paint(pen, DownSigns.Draw(_signs, Render.Camera, wide, static k => Texts.Local(k), words => pen.WidthOf(words, DownSigns.Letters, true)), _model.Signs, Environment.TickCount64 % 1_100_000 / 1000.0);
    }
}
