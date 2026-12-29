// SPDX-License-Identifier: MIT
// The ride on a wild dragon in the rider's own game: two panels of Kiln's HUD editor and the black bars, and what this game says back to the server. The server counts a key's time from
// the word that the key is on the screen, so that word goes out in the step after the frame that drew it.
#pragma warning disable KILNX033
using Kiln;

namespace WarHorse;

internal sealed class DragonRidePanel(Action<DragonRideWord> says, KeyLearner keys)
{
    internal const float StrengthFromTop = 54, KeyFromBottom = 250;
    /// <summary>The server says something at least once a second. After so long without a word the ride is over here.</summary>
    internal const long SilenceMs = 3500;
    /// <summary>What of the game's own display goes away for the whole ride, and what else while a cinema shot runs.</summary>
    internal static readonly IReadOnlyList<GameHudPart>
        Away = [GameHudPart.Hotbar, GameHudPart.Compass, GameHudPart.Quests, GameHudPart.Crosshair, GameHudPart.Boss, GameHudPart.Multitool, GameHudPart.Loot],
        AwayInFilm = [GameHudPart.Vitals, GameHudPart.Buffs, GameHudPart.Notifications, GameHudPart.Shroud];

    private sealed record Heard(DragonRideView Said, long At);

    private readonly DragonRideModel _model = new();
    private readonly DragonRidePainter _painter = new(k => Texts.Local(k));
    private readonly WildPen _pen = new();
    private readonly Dictionary<GameHudPart, IDisposable> _hidden = [];
    private volatile Heard _heard = new(DragonRideView.Nothing, 0);
    private volatile int _drawn;
    private HudPanel? _strength, _key;
    private DragonRideModel? _sample;
    private int _told;
    private bool _down;
    private readonly PressedKeys _pressed = new();

    internal void Attach()
    {
        _strength = Hud.Panel("dragon-strength", new HudPanelOptions
        {
            Title = Texts.Local("dragon-ride/strength"),
            Width = DragonRidePainter.StrengthWidth,
            Height = DragonRidePainter.StrengthHeight,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.TopCenter,
            OffsetY = StrengthFromTop,
            PlayHudOnly = true,
            Preview = ui => Sample(ui, _strength, _painter.Strength),
        });
        _key = Hud.Panel("dragon-key", new HudPanelOptions
        {
            Title = Texts.Local("dragon-ride/key"),
            Width = DragonRidePainter.KeyWidth,
            Height = DragonRidePainter.KeyHeight,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.BottomCenter,
            OffsetY = -KeyFromBottom,
            PlayHudOnly = true,
            Preview = ui => Sample(ui, _key, (pen, model) => _painter.Key(pen, model, Named)),
        });
        (_strength.Visible, _key.Visible) = (false, false);
        Ui.Frame += Draw;
    }

    internal void Detach()
    {
        Ui.Frame -= Draw;
        Forget();
        _strength?.Dispose();
        _key?.Dispose();
        (_strength, _key) = (null, null);
    }

    /// <summary>The server's word (main thread; <see cref="Draw"/> runs on the render thread).</summary>
    internal void Receive(DragonRideView view)
    {
        if (view.Phase == DragonRidePhase.Boards)
        {
            // Another ride: its keys are counted from 1 again.
            (_told, _drawn, _down) = (0, 0, false);
            says(new DragonRideWord(RideWord.Ready, new RideTaste(Settings.Player.MoreTimeForDragonKeys, Settings.Player.DragonCinemaShots, Settings.Player.TameWithoutQuickKeys).Pack()));
        }
        _heard = new(view, Environment.TickCount64);
        Hides();
    }

    /// <summary>Another server, or none.</summary>
    internal void Forget()
    {
        _heard = new(DragonRideView.Nothing, 0);
        Hides();
    }

    private DragonRideView Said => _heard is { } heard && Environment.TickCount64 - heard.At < SilenceMs ? heard.Said : DragonRideView.Nothing;
    /// <summary>The player sits on a dragon.</summary>
    internal bool Rides => Said.Shows;

    /// <summary>One step of the player's game, with what they hold down.</summary>
    internal void Step(PressedKey pressed)
    {
        _pressed.Step(pressed);
        var interact = (pressed & PressedKey.Interact) != 0;
        var said = Said;
        if (!said.Shows)
        {
            _down = false;
            if (_hidden.Count > 0) Hides();
            return;
        }
        // First that the key is there, then that it is down.
        if (_drawn is var drawn && drawn != 0 && drawn != _told) says(new DragonRideWord(RideWord.Seen, _told = drawn));
        if (interact != _down) says(new DragonRideWord((_down = interact) ? RideWord.Holds : RideWord.LetsGo));
    }

    /// <summary>The parts of the game's own display that go away now, and those that come back.</summary>
    private void Hides()
    {
        var said = Said;
        foreach (var part in Away) Hide(part, said.Shows);
        foreach (var part in AwayInFilm) Hide(part, said is { Shows: true, Cinema: true });
    }

    private void Hide(GameHudPart part, bool away)
    {
        if (away == _hidden.ContainsKey(part)) return;
        if (!away)
        {
            _hidden.Remove(part, out var held);
            held!.Dispose();
            return;
        }
        try { if (Ui.GameHud.PartsAvailable) _hidden[part] = Ui.GameHud.Hide(part); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }  // it stays, and is only in the way
    }

    private string? Named(RideAction action) => RideKeyNames.Of(keys, action);

    private void Draw(UiDraw ui)
    {
        if (_strength is not { } strength || _key is not { } key) return;
        var said = HorseHudPanel.StepsAside(Ui.Screens.Current) ? DragonRideView.Nothing : Said;
        var pressed = _pressed.Take();
        // The server answers for them, and says so: what they press themselves is no wrong key.
        _model.Step(said, ui.DeltaSeconds, Settings.Player.TameWithoutQuickKeys ? PressedKey.None : pressed);
        (strength.Visible, key.Visible) = (_model.Alpha > 0, _model.KeyAlpha > 0);
        if (!_model.Showing) return;
        var unit = ui.Height / 1080f;
        _painter.Bars(_pen.On(ui, 0, 0, unit), _model, ui.Width / unit, Named);
        if (_model.Alpha > 0 && strength.IsVisible) _painter.Strength(_pen.On(ui, strength.Rect.X, strength.Rect.Y, strength.Scale), _model);
        if (_model.KeyAlpha > 0 && key.IsVisible) _painter.Key(_pen.On(ui, key.Rect.X, key.Rect.Y, key.Scale), _model, Named);
        // Also where a player has hidden the panel: they know the ride by heart, or want to.
        if (said.Prompt != 0 && _model.Prompt == said.Prompt) _drawn = said.Prompt;
    }

    private void Sample(UiDraw ui, HudPanel? panel, Action<IWildPen, DragonRideModel> draw)
    {
        if (panel is null) return;
        _sample ??= SampleModel();
        draw(_pen.On(ui, panel.Rect.X, panel.Rect.Y, panel.Scale), _sample);
    }

    internal static DragonRideModel SampleModel(RideKey key = RideKey.RollLeft, double after = 0.4)
    {
        var model = new DragonRideModel();
        var said = new DragonRideView { Phase = DragonRidePhase.Rides, Stamina = HorseHudMessage.Pack(0.62), Grips = 2, MostGrips = 3, Prompt = 1, Key = key, WindowMs = 1400 };
        for (var t = 0.0; t < after; t += 0.05) model.Step(said, 0.05);
        return model;
    }
}
