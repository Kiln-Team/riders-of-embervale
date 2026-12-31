// SPDX-License-Identifier: MIT
// The mount keys on a player's game: one set of keys for every animal, and over the mount's bar a small row with the player's own key, the move's name and
// its wait.
#pragma warning disable KILNX033  // KeyBindings.HintKey
using Kiln;

namespace WarHorse;

internal sealed class MountMovePanel(HorseHudPanel horse, Action<MountMoveWord> says, Action<MountHoldWord> holds, Func<Logger?>? log = null, Func<(UiRect Bar, float Scale, double Alpha)?>? other = null)
{
    /// <summary>Free while riding in the game's own settings: G and T do something in the inventory and while building, Y while building, K nothing.</summary>
    internal static readonly string[] DefaultKeys = ["G", "T", "Y", "K"];
    /// <summary>A sample of the game's input this recently: it is in play, with no window and no chat open.</summary>
    internal const long PlayMs = 250;
    /// <summary>The row's height and the room between it and the bar, in the bar's own units.</summary>
    internal const float High = 24, Gap = 4;
    private const float CapHigh = 20, Words = 14, Pad = 5, Between = 6;
    private static readonly Color Ink = Color.FromRgba(0xf1ecd9_ff), Quiet = Color.FromRgba(0x9d998a_ff), Frame = Color.FromRgba(0xfbfff4_eb);

    private readonly MountMoveModel _model = new();
    private readonly KeyBinding?[] _keys = new KeyBinding?[KeyMove.Slots];
    private readonly KeyContext[] _on = [.. Enumerable.Range(0, KeyMove.Slots).Select(_ => new KeyContext())];
    private readonly WildPen _pen = new();
    /// <summary>The keys go on without it: the first of them would stay taken from the game, and a leap would never be let go of.</summary>
    private readonly Alone _picture = new("The row with the mount keys", log ?? (static () => null));
    private long _sampled;
    private volatile bool _window;
    private string _language = "";

    internal void Attach()
    {
        NameKeys();
        Ui.Screens.Changed += OnGameScreen;
        Ui.Frame += Draw;
    }

    internal void Detach()
    {
        Ui.Screens.Changed -= OnGameScreen;
        Ui.Frame -= Draw;
        foreach (var key in _keys) key?.Dispose();
    }

    internal void Hears(HorseHudMessage said) => _model.Hears(said, Environment.TickCount64);
    internal void HearsExtra(bool rides, IReadOnlyList<MountSlot> slots) => _model.HearsExtra(rides, slots, Environment.TickCount64);
    internal void Hears(MountMoveWait wait) => _model.Hears(wait, Environment.TickCount64);
    /// <summary>Another server: what the one before said of an animal's moves is over.</summary>
    internal void Forget() => _model.Forget();
    /// <summary>One sample of the game's input: it comes only in play.</summary>
    internal void Sampled()
    {
        _sampled = Environment.TickCount64;
        _window = false;
    }

    // A controller or a remapped key can still fire inside a window, before the last play sample expires.
    internal void WindowOpened() => _window = true;

    private bool InPlay(long now) => _sampled == 0 || now - _sampled < PlayMs;

    /// <summary>The keys with their words on Kiln's Keys page, again when the player changes the game's language.</summary>
    private void NameKeys()
    {
        var says0 = Texts.Local("key/mount-attack", 1);
        if (_language == says0) return;
        _language = says0;
        for (var i = 0; i < KeyMove.Slots; i++)
        {
            var slot = i + 1;
            _keys[i]?.Dispose();
            _keys[i] = KeyBindings.Register($"kiln-warhorse.move{slot}", DefaultKeys[i], () => Press(slot), Texts.Local("key/mount-attack", slot), Texts.Local("window/title"));
            // Without a move of its own the key is the game's and every other mod's.
            _keys[i]!.SetContext(_on[i], "ridden");
        }
    }

    private void OnGameScreen(GameScreen before, GameScreen now)
    {
        if (HorseHudPanel.StepsAside(now) || now.IsPaused || now.PopupOpen) WindowOpened();
        NameKeys();
    }

    private void Press(int slot)
    {
        var now = Environment.TickCount64;
        if (Client.InGame && InPlay(now) && _model.Press(slot, now) is { } word && !(word.Dragon && _window)) says(word);
    }

    private void Draw(UiDraw ui)
    {
        var now = Environment.TickCount64;
        var moves = _model.Row(now);
        var extra = moves.Count == 0 ? _model.Extra(now) : [];
        var play = InPlay(now);
        for (var i = 0; i < KeyMove.Slots; i++)
            _on[i].Active = play && (moves.Any(move => move.Slot == i + 1) || !_window && extra.Any(slot => slot.Slot == i + 1)) ? "ridden" : null;
        if (_model.Hold(slot => play && Client.InGame && _keys[slot - 1] is { IsDown: true }, now) is { } word) holds(word);
        if (moves.Count > 0) _picture.Does(() => Row(ui, moves, now));
        else if (extra.Count > 0) _picture.Does(() => ExtraRow(ui, extra, now));
    }

    private void Row(UiDraw ui, IReadOnlyList<MountMoveModel.RidingSlot> moves, long now)
    {
        // Over the bar, and gone when it is.
        if (horse.Stands is not { Height: > 0 } bar) return;
        var k = bar.Height / HorseHudPainter.Height;
        _pen.Alpha = 1;
        (string? Key, string Name, double Left)[] row = [.. moves.Select(move =>
            (_keys[move.Slot - 1] is { } key ? KeyBindings.HintKey(key) : null, Label(move), _model.Left(move.Slot, now) is > 0 and var left ? left : move.Quiet ? -1 : 0))];
        var pen = _pen.On(ui, bar.X, bar.Y - (High + Gap) * k, k);
        var wide = Measure(pen, row) * k;
        // Four moves and their costs can be wider than the bar, especially on a controller.
        var scale = Math.Min(k, k * ui.Width / Math.Max(1, wide));
        Paint(_pen.On(ui, Math.Clamp(bar.X, 0, Math.Max(0, ui.Width - wide)), bar.Y - (High + Gap) * scale, scale), row);
    }

    private static string Label(MountMoveModel.RidingSlot move)
    {
        var text = Texts.Local(move.Key);
        if (move.Hold) return Texts.Local("move/held", text);
        return move.Cost > 0 ? $"{text} {move.Cost * 100:0.#}%" : text;
    }

    internal static string? Legend(KeyChord keyboard, KeyChord pad, bool controller)
    {
        if (!pad.IsNone && (controller || keyboard.IsNone)) return pad.ToString()["Pad:".Length..];
        return keyboard.IsNone ? null : keyboard.ToString();
    }

    private void ExtraRow(UiDraw ui, IReadOnlyList<MountSlot> slots, long now)
    {
        if (other?.Invoke() is not { Bar: { Height: > 0 } bar, Scale: > 0 and var k, Alpha: > 0 and var alpha }) return;
        var controller = UiWidgets.Input.Device == UiInputDevice.Gamepad;
        (string? Key, string Name, double Left)[] row = [.. slots.OrderBy(slot => slot.Slot).Select(slot =>
            (slot.Slot is >= 1 and <= KeyMove.Slots ? (_keys[slot.Slot - 1] is { } key ? Legend(key.KeyboardKey, key.PadKey, controller) : null) : slot.KeyNameKey is { } keyName ? Texts.Local(keyName) : null,
                Texts.Local(slot.NameKey), _model.Left(slot.Slot, now)))];
        var pen = _pen.On(ui, bar.X, bar.Y + bar.Height + (Gap + 2) * k, k);
        var width = Measure(pen, row);
        var offset = (bar.Width / k - width) / 2;
        _pen.Alpha = alpha;
        Paint(_pen.On(ui, bar.X + offset * k, bar.Y + bar.Height + (Gap + 2) * k, k), row);
    }

    /// <summary>Total width of a painted move row, for centering it under a bar.</summary>
    internal static float Measure(IWildPen pen, IReadOnlyList<(string? Key, string Name, double Left)> row)
    {
        float x = 0;
        for (var i = 0; i < row.Count; i++)
        {
            var (key, name, left) = row[i];
            var words = left > 0 ? $"{name} {Math.Ceiling(left):0}" : name;
            var cap = key is null ? 0 : KeyCap.WidthOf(pen, key, CapHigh);
            x += Pad + cap + (key is null ? 0 : Pad) + pen.WidthOf(words, Words, false) + Pad;
            if (i + 1 < row.Count) x += Between;
        }
        return x;
    }

    /// <summary>One entry after the other: the key as printed on it, the move's name, and the seconds it still waits; less than 0: it can't be done just now.</summary>
    internal static void Paint(IWildPen pen, IReadOnlyList<(string? Key, string Name, double Left)> row)
    {
        float x = 0;
        foreach (var (key, name, left) in row)
        {
            var waits = left != 0;
            var words = left > 0 ? $"{name} {Math.Ceiling(left):0}" : name;
            var cap = key is null ? 0 : KeyCap.WidthOf(pen, key, CapHigh);
            var wide = Pad + cap + (key is null ? 0 : Pad) + pen.WidthOf(words, Words, false) + Pad;
            pen.Torn(new(x, 0, wide, High));
            if (key is not null) KeyCap.Draw(pen, key, x + Pad + cap / 2, High / 2, CapHigh, waits ? Quiet : Frame, waits ? Quiet : Ink);
            pen.Say(words, x + wide - Pad - pen.WidthOf(words, Words, false), High / 2 - Words * 0.62f, Words, false, waits ? Quiet : Ink);
            x += wide + Between;
        }
    }
}
