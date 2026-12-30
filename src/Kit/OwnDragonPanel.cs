// SPDX-License-Identifier: MIT
// A flight on one's own dragon in the rider's own game: two panels of Kiln's HUD editor, and the words to the server about the keys for her fire.
#pragma warning disable KILNX033
using Kiln;

namespace WarHorse;

/// <param name="clock">Milliseconds that go on; null: the computer's own.</param>
/// <param name="showTips">Whether riding tips are shown; null: the player's setting.</param>
/// <param name="barrelRoll">Which input rolls in the air; null: the server's setting.</param>
internal sealed class OwnDragonPanel(Action<OwnDragonWord> says, KeyLearner keys, Func<long>? clock = null, Func<bool>? showTips = null, Func<BarrelRoll>? barrelRoll = null)
{
    internal const float BreathFromBottom = 96, KeysFromBottom = 190;
    /// <summary>The server says something at least once a second. After so long without a word the flight is over here.</summary>
    internal const long SilenceMs = 3500;
    /// <summary>What of the game's own display goes away: she carries no hotbar.</summary>
    private static readonly GameHudPart[] s_away = [GameHudPart.Hotbar, GameHudPart.Multitool];

    private sealed record Heard(OwnDragonView Said, long At);

    private readonly OwnDragonModel _model = new();
    private readonly OwnDragonPainter _painter = new(k => Texts.Local(k));
    private readonly WildPen _pen = new();
    private readonly Dictionary<GameHudPart, IDisposable> _hidden = [];
    private volatile Heard _heard = new(OwnDragonView.Nothing, 0);
    private HudPanel? _breath, _hints;
    private OwnDragonModel? _sample;
    private bool _aims, _fires, _both;
    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private readonly Func<bool> _showTips = showTips ?? (static () => Settings.Player.ShowRidingTips);
    private readonly Func<BarrelRoll> _barrelRoll = barrelRoll ?? (static () => Settings.Rules.BarrelRoll);
    /// <summary>When their keys were read last. After a window, or as they have only just got on, no click is a bite until then: it may be the one that shut the window. The other moves' keys wait as long.</summary>
    private long _read, _quietUntil;
    // Menus can open and shut between two input samples. Only the sampling thread touches the click itself.
    private volatile bool _lostClick = true;
    internal void LostClick() => _lostClick = true;
    /// <summary>The server has heard that the other one was pressed, and not yet that it was let go of.</summary>
    private bool _shot;
    /// <summary>Where her breath bar stood in this frame, for the move row below it.</summary>
    internal (UiRect Bar, float Scale, double Alpha)? MoveAnchor { get; private set; }
    /// <summary>So long without a look at their keys: the game reads none while a screen of its own, one of Kiln's or another window is in front (Kiln's docs, client-game-input.md).</summary>
    internal const long UnreadMs = 300;
    /// <summary>One step of their world counts for no more than this, so that a stutter is no closed eye.</summary>
    private const long StepMs = 50;
    private long _waited, _unread;

    internal void Attach()
    {
        _breath = Hud.Panel("own-dragon", new HudPanelOptions
        {
            Title = Texts.Local("own-dragon/name"),
            Width = OwnDragonPainter.BreathWidth,
            Height = OwnDragonPainter.BreathHeight,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.BottomCenter,
            OffsetY = -BreathFromBottom,
            PlayHudOnly = true,
            Preview = ui => Sample(ui, _breath, (pen, model) => _painter.Breath(pen, model)),
        });
        _hints = Hud.Panel("own-dragon-keys", new HudPanelOptions
        {
            Title = Texts.Local("own-dragon/keys"),
            Width = OwnDragonPainter.KeysWidth,
            Height = OwnDragonPainter.KeysHeight,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.BottomCenter,
            OffsetY = -KeysFromBottom,
            PlayHudOnly = true,
            Preview = ui => Sample(ui, _hints, (pen, model) => PaintKeys(pen, model)),
        });
        (_breath.Visible, _hints.Visible) = (false, false);
        Ui.Screens.Changed += ScreenChanged;
        Ui.Frame += Draw;
    }

    internal void Detach()
    {
        Ui.Screens.Changed -= ScreenChanged;
        Ui.Frame -= Draw;
        Forget();
        _breath?.Dispose();
        _hints?.Dispose();
        (_breath, _hints) = (null, null);
    }

    private void ScreenChanged(GameScreen before, GameScreen now)
    {
        if (HorseHudPanel.StepsAside(now) || now.IsPaused || now.PopupOpen) LostClick();
    }

    /// <summary>The server's word (main thread; <see cref="Draw"/> runs on the render thread).</summary>
    internal void Receive(OwnDragonView view)
    {
        if (view.Phase == OwnDragonShows.Asks)
        {
            (_aims, _shot) = (false, false);
            says(new OwnDragonWord(OwnWord.Ready));
        }
        if (!view.Shows || !Said.Shows) LostClick();
        _heard = new(view, Environment.TickCount64);
        Hides();
    }

    /// <summary>Another server, or none.</summary>
    internal void Forget()
    {
        _heard = new(OwnDragonView.Nothing, 0);
        (_aims, _fires, _shot, _both) = (false, false, false, false);
        LostClick();
        MoveAnchor = null;
        Hides();
    }

    private OwnDragonView Said => _heard is { } heard && Environment.TickCount64 - heard.At < SilenceMs ? heard.Said : OwnDragonView.Nothing;
    /// <summary>The player sits on a dragon.</summary>
    internal bool Rides => Said.Shows;

    /// <summary>One step of the player's game, with which keys for her fire are down.</summary>
    /// <param name="aims">The one that aims it and holds it back, and <paramref name="fires"/> the one that lights it: it burns while both are down.</param>
    /// <returns>They fly her: those keys belong to her.</returns>
    internal bool Step(bool aims, bool fires)
    {
        // Both down, whichever came first: that lights it, once.
        var both = aims && fires;
        var pressed = both && !_both;
        var now = _clock();
        // A held button on return from a window (or on mounting) belongs to the old screen.
        if (_lostClick || now - _read >= MountMovePanel.PlayMs) (_lostClick, _quietUntil) = (false, now + MountMovePanel.PlayMs);
        _read = now;
        // As it goes down, and once: at the release every bite would be late by the length of the click. Beside the other one, or as that is let go of, it is no bite; and if that one follows, her fire gathers after the bite.
        var said = Said;
        var bite = fires && !_fires && !aims && !_aims && now >= _quietUntil && said.Phase == OwnDragonShows.Stands && (said.Moves & OwnMoves.Bite) != 0;
        (_both, _fires, _unread) = (both, fires, 0);
        // Said also when nothing has been heard of her for a while: or she would burn on, and hold her fire back, with no key down.
        if (_shot && !fires)
        {
            _shot = false;
            says(new OwnDragonWord(OwnWord.Stops));
        }
        if (!said.Shows)
        {
            if (_aims && !aims) says(new OwnDragonWord(OwnWord.Rests));
            _aims = false;
            if (_hidden.Count > 0) Hides();
            return false;
        }
        if (aims != _aims) says(new OwnDragonWord((_aims = aims) ? OwnWord.Aims : OwnWord.Rests));
        if (pressed)
        {
            _shot = true;
            says(new OwnDragonWord(OwnWord.Fires));
        }
        else if (bite) says(new OwnDragonWord(OwnWord.Bites));
        return true;
    }

    /// <summary>One step of the player's world, whether their keys are read in it or not. Where they aren't nobody would ever hear that they let go: she would burn on, or hold her fire back, until the map is shut.</summary>
    internal void Waits(long now)
    {
        var passed = Math.Clamp(now - _waited, 0, StepMs);
        _waited = now;
        _unread = Math.Min(UnreadMs, _unread + passed);
        if (_unread >= UnreadMs)
        {
            LostClick();
            if (!_aims && !_shot) return;
            (_aims, _shot) = (false, false);
            says(new OwnDragonWord(OwnWord.Breaks));
        }
    }

    private void Hides()
    {
        var away = Said.Shows;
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

    private string? Named(RideAction action) => RideKeyNames.Of(keys, action);

    private void Draw(UiDraw ui)
    {
        MoveAnchor = null;
        if (_breath is not { } breath || _hints is not { } hints) return;
        StepHud(ui.DeltaSeconds, HorseHudPanel.StepsAside(Ui.Screens.Current));
        (breath.Visible, hints.Visible) = (_model.Alpha > 0, _model.Keys > 0);
        if (_model.Alpha > 0 && breath.IsVisible)
        {
            MoveAnchor = (breath.Rect, breath.Scale, _model.Alpha);
            _painter.Breath(_pen.On(ui, breath.Rect.X, breath.Rect.Y, breath.Scale), _model, showNeeds: Settings.Player.ShowWhatMyMountNeeds);
        }
        if (_model.Landing > 0 && breath.IsVisible) _painter.Landing(_pen.On(ui, breath.Rect.X, breath.Rect.Y, breath.Scale), _model, Named);
        // Exactly in the middle, for that is where their look goes: no panel somebody can move.
        if (_model.Mark > 0) _painter.Mark(_pen.On(ui, 0, 0, ui.Height / 1080), _model, ui.Width / ui.Height * 540, 540);
        if (_model.Charge > 0) _painter.Charge(_pen.On(ui, 0, 0, ui.Height / 1080), _model, ui.Width / ui.Height * 540, 540);
        if (_model.Keys > 0 && hints.IsVisible) PaintKeys(_pen.On(ui, hints.Rect.X, hints.Rect.Y, hints.Scale));
    }

    internal void PaintKeys(IWildPen pen, OwnDragonModel? model = null) => _painter.Keys(pen, model ?? _model, Named, _barrelRoll());

    internal IReadOnlyList<OwnKeys> KeysShown(OwnDragonShows? shows = null) =>
        _painter.Rows(Named, shows ?? (_model.Now.Shows ? _model.Now.Phase : OwnDragonShows.Flies), (_model.Now.Moves & OwnMoves.Bite) != 0, _barrelRoll());

    internal OwnDragonModel StepHud(double seconds, bool aside = false)
    {
        _model.Step(aside ? OwnDragonView.Nothing : Said, seconds, showTips: _showTips());
        return _model;
    }

    private void Sample(UiDraw ui, HudPanel? panel, Action<IWildPen, OwnDragonModel> draw)
    {
        if (panel is null) return;
        _sample ??= SampleModel();
        draw(_pen.On(ui, panel.Rect.X, panel.Rect.Y, panel.Scale), _sample);
    }

    internal static OwnDragonModel SampleModel(double share = 0.72, bool burns = false, bool spent = false, double after = 3, OwnDragonShows shows = OwnDragonShows.Flies)
    {
        var model = new OwnDragonModel();
        var said = new OwnDragonView { Phase = shows, Stamina = HorseHudMessage.Pack(share), Burns = burns, Spent = spent, Learns = true,
            Moves = shows == OwnDragonShows.Stands ? OwnMoves.Ground : OwnMoves.None };
        for (var t = 0.0; t < after; t += 0.05) model.Step(said, 0.05);
        return model;
    }
}
