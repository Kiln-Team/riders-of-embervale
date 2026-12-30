// SPDX-License-Identifier: MIT
// What the rider of a wild dragon sees of the ride: which key now and how long there is for it, her strength, how well they still hold on, and black bars while a cinema shot runs.
// The painter draws with the pen of the wild horses, so a test can draw all of it without a game.
using Kiln;

namespace WarHorse;

/// <summary>What is on the rider's screen, from one frame to the next.</summary>
internal sealed class DragonRideModel
{
    internal const double FadeIn = 0.15, FadeOut = 0.4, BarsIn = 0.45, KeyIn = 0.06, KeyOut = 0.12, AnswerFor = 0.5, YoursAt = 3.4, GoesAfter = DragonRideNumbers.HandsOver + 0.5;
    /// <summary>So long at most a right key stays right here without a word of the server about it.</summary>
    private const double WaitsFor = 1.5;

    private double _phase;

    /// <summary>The last word that said something. It stays while everything fades.</summary>
    internal DragonRideView Now { get; private set; } = DragonRideView.Nothing;
    /// <summary>Of the bar and the grips, and of the black bars: 0 is gone, 1 is there.</summary>
    internal double Alpha { get; private set; }
    internal double Bars { get; private set; }
    /// <summary>What she has left, of what she had when the ride began.</summary>
    internal HudMeter Strength { get; } = new();

    /// <summary>The key that is asked for, or was last; how clearly it is there; and the share of its time that is left.</summary>
    internal RideKey Key { get; private set; }
    internal int Prompt { get; private set; }
    internal double KeyAlpha { get; private set; }
    internal double Left { get; private set; }
    private double _window, _since;
    /// <summary>What came of the last key, for a moment: 1 as it comes, 0 when that is over.</summary>
    internal RideAnswer Answer { get; private set; }
    internal double Answers { get; private set; }
    private (int Prompt, RideAnswer Answer) _answered;
    /// <summary>What the player's own game has said to a key already, by the same rules as the server, and how long ago.</summary>
    private (int Prompt, KeySays Says, double Ago) _mine;
    private PressedKey _was;
    private static readonly RideAction[] s_actions = Enum.GetValues<RideAction>();
    private readonly KeyPress[] _keys = Array.ConvertAll(s_actions, static _ => new KeyPress());
    /// <summary>How each key of the plate answers the player's finger, and how the whole plate does.</summary>
    internal KeyPress Press(RideAction action) => _keys[(int)action];
    internal KeyPress Plate { get; } = new();
    /// <summary>Interact has to stay down.</summary>
    internal bool Holds { get; private set; }

    /// <summary>"It is yours". And how to let go: only where she isn't theirs after all, once that is decided and the other line is gone. Before that the key does nothing.</summary>
    internal double Yours { get; private set; }
    internal double Goes { get; private set; }

    internal bool Showing => Alpha > 0 || Bars > 0 || KeyAlpha > 0 || Yours > 0 || Goes > 0;

    /// <param name="said">The server's last word.</param>
    /// <param name="seconds">Since the last frame.</param>
    /// <param name="pressed">What the player holds down in this frame.</param>
    internal void Step(DragonRideView said, double seconds, PressedKey pressed = PressedKey.None)
    {
        seconds = Math.Clamp(double.IsFinite(seconds) ? seconds : 0, 0, 0.25);
        var full = Math.Max(HorseHudMessage.Unpack(said.Full), 0.01);
        if (said.Shows)
        {
            _phase = said.Phase == Now.Phase ? _phase + seconds : 0;
            var share = Math.Clamp(HorseHudMessage.Unpack(said.Stamina) / full, 0, 1);
            if (!Now.Shows || !Showing) (_answered, Prompt, KeyAlpha, Answers, _mine, _was) = ((said.Answered, said.Answer), 0, 0, 0, default, pressed);
            if (Alpha <= 0) Strength.Jump(share);
            else Strength.Aim(share);
            Now = said;
        }
        else _phase += seconds;
        Alpha = Toward(Alpha, said is { Shows: true, Cinema: false } && said.Phase is DragonRidePhase.Rides or DragonRidePhase.Breaks or DragonRidePhase.Throws ? 1 : 0, seconds / (said.Shows ? FadeIn : FadeOut));
        Bars = Toward(Bars, said is { Shows: true, Cinema: true } ? 1 : 0, seconds / BarsIn);

        foreach (var action in s_actions) Press(action).Step((pressed & PressedKeys.Of(action)) != 0, KeySays.Nothing, seconds);
        Plate.Step(false, KeySays.Nothing, seconds);
        _mine.Ago += seconds;
        if (said.Shows && (said.Answered != _answered.Prompt || said.Answered != 0 && said.Answer == RideAnswer.LetGo && _answered.Answer != RideAnswer.LetGo))
        {
            _answered = (said.Answered, said.Answer);
            // What the player has seen already isn't said twice; letting go follows a right hold on the same prompt.
            if (said.Answer != RideAnswer.LetGo && _mine.Prompt == said.Answered && _mine.Says == SaysOf(said.Answer)) Answer = said.Answer;
            else Says(said.Answer);
        }
        else Answers = Toward(Answers, 0, seconds / AnswerFor);
        var asks = said is { Shows: true, Prompt: not 0, Cinema: false };
        if (asks && said.Prompt != Prompt)
        {
            (Prompt, Key, _window, _since, KeyAlpha, Answers) = (said.Prompt, said.Key, said.WindowMs / 1000.0, 0, 0, 0);
            Plate.Clear();
        }
        else if (asks)
        {
            _since += seconds;
            if (_mine.Prompt == Prompt && _mine is { Says: KeySays.Right, Ago: < WaitsFor }) Answers = Math.Max(Answers, 0.01);
        }
        // A wrong one that nobody can have meant for this key says nothing, as on the server.
        if (asks && DragonRideKeys.Means(_was, pressed) is not RideKey.None and var meant && (_mine.Prompt != Prompt || _mine.Says != KeySays.Right) && (meant == Key || _since > 0))
        {
            _mine = (Prompt, meant == Key ? KeySays.Right : KeySays.Wrong, 0);
            Says(meant == Key ? RideAnswer.Right : RideAnswer.Wrong);
        }
        _was = pressed;
        Holds = said is { Shows: true, Holds: true };
        Left = asks && _window > 0 ? Math.Clamp(1 - _since / _window, 0, 1) : Holds ? 1 : Left;
        // What was asked for stays while it says whether that was right, and as long as interact has to stay down.
        KeyAlpha = Toward(KeyAlpha, asks || Holds || Answers > 0 ? 1 : 0, seconds / (asks ? KeyIn : KeyOut));

        Yours = Toward(Yours, said.Phase == DragonRidePhase.Ends && _phase >= YoursAt ? 1 : 0, seconds / 0.8);
        Goes = Toward(Goes, said is { Shows: true, Phase: DragonRidePhase.Glides } && _phase >= GoesAfter && Yours <= 0 ? 1 : 0, seconds / FadeOut);
        Strength.Step(seconds);
    }

    private static KeySays SaysOf(RideAnswer answer) => answer switch { RideAnswer.None => KeySays.Nothing, RideAnswer.Right => KeySays.Right, _ => KeySays.Wrong };

    private void Says(RideAnswer answer)
    {
        (Answer, Answers) = (answer, 1);
        if (answer != RideAnswer.None) Plate.Tells(SaysOf(answer), AnswerFor);
    }

    private static double Toward(double from, double to, double step) => from < to ? Math.Min(to, from + step) : Math.Max(to, from - step);
}

internal sealed class DragonRidePainter(Func<string, string> text)
{
    internal const float StrengthWidth = 460, StrengthHeight = 74, KeyWidth = 340, KeyHeight = 196;
    /// <summary>How much of the screen's height each black bar takes.</summary>
    internal const float BarHigh = 0.115f;

    private static readonly Color Ink = Color.FromRgba(0xfffbec_ff), Groove = Color.FromRgba(0x14130f_cc), Plate = Color.FromRgba(0x26241f_d8), Edge = Color.FromRgba(0xffe9a8_ff),
        From = Color.FromRgba(0xb8463c_ff), To = Color.FromRgba(0xf0b06a_ff), Lost = Color.FromRgba(0xfffbec_ff), Middle = Color.FromRgba(0xfffbec_99),
        Right = KeyLook.Right, Wrong = KeyLook.Wrong, Time = Color.FromRgba(0xf3d692_ff), Black = Color.FromRgba(0x000000_ff);

    /// <summary>The picture of a side, and of forward and back; null where the key alone says it.</summary>
    internal static string? ArrowOf(RideKey key) => key switch
    {
        RideKey.RollLeft => "icons/wild/lean-left.png",
        RideKey.RollRight => "icons/wild/lean-right.png",
        RideKey.Spur => "icons/wild/lean-forward.png",
        RideKey.Rein => "icons/wild/lean-back.png",
        _ => null,
    };

    internal static string WordOf(RideKey key) => key switch
    {
        RideKey.RollLeft => "dragon-ride/roll-left",
        RideKey.RollRight => "dragon-ride/roll-right",
        RideKey.Rein => "dragon-ride/rein",
        RideKey.Spur => "dragon-ride/spur",
        RideKey.Beat => "dragon-ride/beat",
        _ => "dragon-ride/hold",
    };

    /// <summary>What the rider presses for it, one after the other and all held.</summary>
    internal static RideAction[] ActionsOf(RideKey key) => key switch
    {
        RideKey.RollLeft => [RideAction.Left],
        RideKey.RollRight => [RideAction.Right],
        RideKey.Rein => [RideAction.Sprint, RideAction.Back],
        RideKey.Spur => [RideAction.Sprint, RideAction.Forward],
        RideKey.Beat => [RideAction.Jump],
        RideKey.Hold => [RideAction.Interact],
        _ => [],
    };

    /// <summary>What a controller has no key for is named: the button by what it does, the stick by a picture of the way it goes.</summary>
    private static string? ButtonOf(RideKey key) => key switch
    {
        RideKey.Rein or RideKey.Spur => "key/sprint",
        RideKey.Beat => "key/jump",
        RideKey.Hold => "key/interact",
        _ => null,
    };

    /// <summary>Over the whole screen, <paramref name="wide"/> units of a screen 1080 high.</summary>
    internal void Bars(IWildPen pen, DragonRideModel m, float wide, Func<RideAction, string?> named)
    {
        const float high = 1080;
        Bars(pen, m.Bars, wide);
        if (m.Yours > 0) Middles(pen, text("dragon-ride/yours"), wide / 2, high * (1 - BarHigh) - 92, 44, true, m.Yours);
        if (m.Goes <= 0) return;
        // Where the own dragon's line stands that says how to land.
        pen.Alpha = m.Goes;
        KeyCap.Line(pen, named(RideAction.Sneak), text("key/sneak-only"), text("dragon-ride/let-go"), wide / 2, high - OwnDragonPanel.BreathFromBottom - OwnDragonPainter.BreathHeight - 6 - KeyCap.LineHeight);
    }

    /// <summary>Only the black, so much of it, 0 to 1.</summary>
    internal static void Bars(IWildPen pen, double there, float wide)
    {
        const float high = 1080;
        pen.Alpha = 1;
        var bar = high * BarHigh * (float)Soft(there);
        if (bar <= 0.5f) return;
        pen.Fill(new(0, 0, wide, bar), Black);
        pen.Fill(new(0, high - bar, wide, bar), Black);
    }

    private static void Middles(IWildPen pen, string words, float x, float y, float size, bool bold, double alpha)
    {
        pen.Alpha = alpha;
        pen.Say(words, x - pen.WidthOf(words, size, bold) / 2, y, size, bold, Ink);
    }

    /// <summary>Her strength, where the breaks are, and the grips that are left.</summary>
    internal void Strength(IWildPen pen, DragonRideModel m)
    {
        pen.Alpha = m.Alpha;
        pen.Torn(new(0, 0, StrengthWidth, StrengthHeight));
        var name = text("dragon-ride/strength");
        pen.Say(name, 34, 10, 19, true, Ink);
        // One hand for each time they may slip. A lost one stays as a shadow, so nobody has to count.
        const float hand = 26;
        for (var i = 0; i < m.Now.MostGrips; i++)
        {
            var at = new Box(StrengthWidth - 34 - (m.Now.MostGrips - i) * (hand + 4), 7, hand, hand);
            pen.Alpha = m.Alpha * (i < m.Now.Grips ? 1 : 0.22);
            pen.Picture("icons/wild/grip.png", at, i < m.Now.Grips ? m.Now.Grips == 1 ? Wrong : StablePainter.Icon : Ink);
        }
        pen.Alpha = m.Alpha;
        var bar = new Box(34, 41, StrengthWidth - 68, 14);
        pen.Fill(bar, Groove);
        if (m.Strength.Lost > m.Strength.Fill) pen.Fill(bar with { Width = bar.Width * (float)Math.Min(1, m.Strength.Lost) }, Lost);
        const int steps = 40;
        var full = bar.Width * (float)Math.Clamp(m.Strength.Fill, 0, 1);
        for (var i = 0; i < steps && full > 0.5f; i++) pen.Fill(new(bar.X + full * i / steps, bar.Y, full * (steps - i) / steps, bar.Height), HorseHudColors.Mix(From, To, (i + 0.5) / steps));
        var row = m.Now.Full >= HorseHudMessage.Full ? DragonRideRow.Air : DragonRideRow.Ground;
        foreach (var rests in row.Breaks) pen.Fill(new(bar.X + bar.Width * (float)(rests / row.Stamina) - 1, bar.Y - 3, 2, bar.Height + 6), Middle);
    }

    /// <summary>The key now: a plate with the player's own keys (or a controller's button and the way of its stick), the word under it, and a line that runs out.</summary>
    internal void Key(IWildPen pen, DragonRideModel m, Func<RideAction, string?> named)
    {
        var said = m.Answers > 0;
        // What has to stay down is right as long as it does.
        var ring = said ? m.Answer == RideAnswer.Right ? Right : Wrong : m.Holds ? HorseHudColors.Mix(Edge, Right, m.Press(RideAction.Interact).Down) : Edge;
        pen.Alpha = m.KeyAlpha;
        const float high = 96, most = KeyWidth - 34;
        var middle = KeyWidth / 2 + m.Plate.Aside;
        // It comes in a little larger than it stays, and a right one jumps once.
        var grows = said && m.Answer == RideAnswer.Right ? 6 * (float)m.Answers : 5 * (1 - (float)m.KeyAlpha);
        void Plates(float wide)
        {
            var from = middle - wide / 2 - 14;
            KeyLook.Ring(pen, m.KeyAlpha, new(from - 3, 0, wide + 34, high + 6), 14, m.Plate);
            pen.Fill(new(from - 3 - grows, -grows, wide + 34 + 2 * grows, high + 6 + 2 * grows), ring, 14);
            pen.Fill(new(from - grows, 3 - grows, wide + 28 + 2 * grows, high + 2 * grows), Plate with { A = 0xff }, 12);
        }

        var arrow = ArrowOf(m.Key);
        var keys = Array.ConvertAll(ActionsOf(m.Key), a => named(a));
        if (keys.Length > 0 && !keys.Contains(null))
        {
            // A roll has its way beside the key, on the side it goes to.
            const float cap = 68, plus = 34, way = 40;
            var side = m.Key switch { RideKey.RollLeft => -1, RideKey.RollRight => 1, _ => 0 };
            var beside = (keys.Length - 1) * plus + (side == 0 ? 0 : way + 10);
            // Two long names on one plate: each has its share of the room.
            var widths = Array.ConvertAll(keys, k => KeyCap.WidthOf(pen, k!, cap));
            var room = Math.Min(1, (most - beside) / widths.Sum());
            var wide = widths.Sum() * room + beside;
            Plates(wide);
            var x = middle - wide / 2;
            if (side < 0) x += way + 10;
            for (var i = 0; i < keys.Length; i++)
            {
                if (i > 0)
                {
                    pen.Say("+", x + (plus - pen.WidthOf("+", 30, true)) / 2, 3 + high / 2 - 20, 30, true, said ? ring : Ink);
                    x += plus;
                }
                KeyLook.Cap(pen, m.KeyAlpha, keys[i]!, x + widths[i] * room / 2, 3 + high / 2, cap, ring, said ? ring : Ink, m.Press(ActionsOf(m.Key)[i]), widths[i] * room);
                x += widths[i] * room;
            }
            if (side != 0) pen.Picture(arrow!, new(side < 0 ? middle - wide / 2 : middle + wide / 2 - way, 3 + (high - way) / 2, way, way), ring);
            Crosses(wide);
        }
        else
        {
            const float big = 34, picture = 74, gap = 14;
            // A controller's button has only the name of what it does, and that is long in some languages.
            var button = ButtonOf(m.Key) is { } what ? text(what) : null;
            var size = button is null ? big : Math.Min(big, big * (most - picture - gap - 36) / Math.Max(1, pen.WidthOf(button, big, true)));
            var letters = button is null ? 0 : Math.Max(56, pen.WidthOf(button, size, true) + 36);
            var wide = letters + (arrow is null ? 0 : picture) + (button is not null && arrow is not null ? gap : 0);
            Plates(wide);
            var x = middle - wide / 2;
            if (button is not null)
            {
                pen.Say(button, x + (letters - pen.WidthOf(button, size, true)) / 2, 3 + (high - size) / 2 - 3, size, true, HorseHudColors.Mix(Ink, ring, m.Press(ActionsOf(m.Key)[0]).Down));
                x += letters + gap;
            }
            if (arrow is not null) KeyLook.Arrow(pen, m.KeyAlpha, arrow, x + picture / 2, 3 + high / 2, picture, ring, m.Press(ActionsOf(m.Key)[^1]));
            Crosses(wide);
        }

        void Crosses(float wide) => KeyLook.Cross(pen, m.KeyAlpha, new(middle - wide / 2 - 17, 0, wide + 34, 60), m.Plate);

        var word = text(WordOf(m.Key));
        pen.Say(word, middle - pen.WidthOf(word, 26, true) / 2, high + 16, 26, true, said ? ring : Ink);
        var line = new Box(middle - 110, high + 56, 220, 9);
        pen.Fill(line, Groove, 4);
        // It runs out to the middle: it is read from the corner of the eye.
        var left = line.Width * (float)Math.Clamp(said ? 1 : m.Left, 0, 1);
        if (left > 1) pen.Fill(new(middle - left / 2, line.Y, left, line.Height), said ? ring : m.Left < 0.3 ? Wrong : Time, 4);
    }

    private static double Soft(double t) => t * t * (3 - 2 * t);
}
