// SPDX-License-Identifier: MIT
// What a rider sees of their own dragon: how much breath she has left, for her wings and her fire, and in the first moments which keys there are.
using Kiln;

namespace WarHorse;

/// <summary>What is on the rider's screen, from one frame to the next.</summary>
internal sealed class OwnDragonModel
{
    internal const double FadeIn = 0.3, FadeOut = 0.5, KeysFrom = 1.2, KeysFor = 15, KeysFade = 0.8, GlowIn = 0.2, MarkIn = 0.15, MarkTurns = 0.12, ChargeIn = 0.08, ChargeOut = 0.25;

    private double _since;

    internal OwnDragonView Now { get; private set; } = OwnDragonView.Nothing;
    internal double Alpha { get; private set; }
    internal double Clock { get; private set; }
    /// <summary>The keys: only in their first flights, and there in the first moments.</summary>
    internal double Keys { get; private set; }
    /// <summary>First-ride tips are active for this view.</summary>
    internal bool Learns { get; private set; }
    /// <summary>1 while she breathes fire.</summary>
    internal double Glow { get; private set; }
    internal HudMeter Breath { get; } = new(flows: true);
    /// <summary>The mark in the middle of the picture: how much of it there is, and how much of it says creature, wall, or that the fire doesn't get there.</summary>
    internal double Mark { get; private set; }
    internal double Creature { get; private set; }
    internal double Wall { get; private set; }
    internal double Short { get; private set; }
    /// <summary>The bar of the fire they hold back: how much of it is there to see; how full it is, 0 to 1; and what of it says that she can fire, and that there is no more to come.</summary>
    internal double Charge { get; private set; }
    internal double Held => Math.Min(1, _held / DragonCharge.Full);
    internal double Ready { get; private set; }
    internal double Full { get; private set; }
    private double _held;
    /// <summary>The line about landing, and what it says or said last.</summary>
    internal double Landing { get; private set; }
    internal OwnLanding Lands { get; private set; }

    internal bool Charging { get; private set; }

    internal bool Showing => Alpha > 0 || Keys > 0 || Mark > 0;

    internal void Step(OwnDragonView said, double seconds, bool showTips = true)
    {
        seconds = Math.Clamp(double.IsFinite(seconds) ? seconds : 0, 0, 0.25);
        Clock += seconds;
        if (said.Shows)
        {
            var share = HorseHudMessage.Unpack(said.Stamina);
            // On the ground there are other keys than in the air.
            _since = Now.Shows && Now.Phase == said.Phase ? _since + seconds : 0;
            if (Alpha <= 0) Breath.Jump(share);
            else Breath.Aim(share);
        }
        // The last word stays while everything fades.
        Now = said.Shows || Alpha <= 0 ? said : Now with { Phase = OwnDragonShows.Nothing, Burns = false, Charges = false };
        Learns = showTips && (said.Shows ? said.Learns : Alpha > 0 && Learns);
        Alpha = Toward(Alpha, said.Shows ? 1 : 0, seconds / (said.Shows ? FadeIn : FadeOut));
        var reads = said.Shows && Learns && _since is >= KeysFrom and < KeysFrom + KeysFor;
        Keys = Toward(Keys, reads ? 1 : 0, seconds / KeysFade);
        Glow = Toward(Glow, said is { Shows: true, Burns: true } ? 1 : 0, seconds / GlowIn);
        // The server says that it gathers, and this game counts: so the bar runs as smoothly as their picture. It stays as full as it was while it goes.
        var charges = said is { Shows: true, Charges: true };
        if (charges) _held = Charging ? _held + seconds : 0;
        Charging = charges;
        Charge = Toward(Charge, charges ? 1 : 0, seconds / (charges ? ChargeIn : ChargeOut));
        Ready = Toward(Ready, _held >= DragonCharge.Ready ? 1 : 0, seconds / ChargeIn);
        Full = Toward(Full, _held >= DragonCharge.Full ? 1 : 0, seconds / ChargeIn);
        Breath.Step(seconds);
        var lands = said.Shows ? said.Landing : OwnLanding.None;
        // The key that lands her stands in this line and nowhere else: with the others it is there from any height.
        if (reads && lands == OwnLanding.None && said is { Phase: OwnDragonShows.Flies, Mark: OwnMark.None }) lands = OwnLanding.Can;
        if (lands != OwnLanding.None) Lands = lands;
        Landing = Toward(Landing, lands != OwnLanding.None ? 1 : 0, seconds / FadeIn);
        // It goes over from one to the other: along the edge of a hill they change from step to step.
        var (mark, turns) = (said.Shows ? said.Mark : OwnMark.None, Mark <= 0 ? 1 : seconds / MarkTurns);
        if (mark != OwnMark.None)
            (Creature, Wall, Short) = (Toward(Creature, mark == OwnMark.Creature ? 1 : 0, turns), Toward(Wall, mark == OwnMark.Wall ? 1 : 0, turns), Toward(Short, mark is OwnMark.Far or OwnMark.Hidden ? 1 : 0, turns));
        Mark = Toward(Mark, mark != OwnMark.None ? 1 : 0, seconds / MarkIn);
    }

    private static double Toward(double from, double to, double step) => from < to ? Math.Min(to, from + step) : Math.Max(to, from - step);
}

/// <summary>A key as it is printed on their keyboard; or in words, where nobody knows it.</summary>
internal readonly record struct OwnKey(string Says, bool Known);

/// <summary>One or two keys and what they do.</summary>
/// <param name="Together">Both at once; else either.</param>
internal sealed record OwnKeys(IReadOnlyList<OwnKey> Keys, bool Together, string Does);

internal sealed class OwnDragonPainter(Func<string, string> text)
{
    internal const float BreathWidth = 400, BreathHeight = 68, KeysWidth = 980, KeysHeight = 136, KeysRow = 62;
    private const int InARow = 4;

    private static readonly Color Ink = Color.FromRgba(0xfffbec_ff), Groove = Color.FromRgba(0x14130f_cc), From = Color.FromRgba(0xb98f4c_ff), To = Color.FromRgba(0xf3d692_ff),
        FireFrom = Color.FromRgba(0xd2502a_ff), FireTo = Color.FromRgba(0xffb45a_ff), Empty = Color.FromRgba(0xe8604c_ff), Pale = Color.FromRgba(0x9a958a_ff);

    /// <summary>Her keys, in the order they are read in. The one that lands her has a line of its own (<see cref="Landing"/>).</summary>
    internal IReadOnlyList<OwnKeys> Rows(Func<RideAction, string?> named, OwnDragonShows shows = OwnDragonShows.Flies, bool bite = true, BarrelRoll roll = BarrelRoll.Both)
    {
        var (forward, back, sprint, jump, sneak) = (Key(RideAction.Forward, "key/forward"), Key(RideAction.Back, "key/back"), Key(RideAction.Sprint, "key/sprint"), Key(RideAction.Jump, "key/jump"), Key(RideAction.Sneak, "key/sneak-only"));
        OwnKey[] sides = named(RideAction.Left) is { } left && named(RideAction.Right) is { } right ? [new(left, true), new(right, true)] : [new(text("key/side"), false)];
        // The first one alone gathers it.
        OwnKeys fire = new([new(text("key/block"), false), new(text("key/attack"), false)], true, text("own-dragon/fire"));
        if (shows == OwnDragonShows.Stands)
            return
            [
                new([forward], false, text("own-dragon/walk")), new(sides, false, text("own-dragon/turn")),
                .. bite ? new[] { new OwnKeys([new(text("key/attack"), false)], false, text("own-dragon/bite")) } : Array.Empty<OwnKeys>(),
                fire,
                new([jump], false, text("own-dragon/fly")), new([sneak], false, text("own-dragon/get-off")),
            ];
        OwnKeys[] rollRow = roll switch
        {
            BarrelRoll.Both or BarrelRoll.DoubleTap => [new(sides, false, text("own-dragon/roll"))],
            BarrelRoll.DodgeRoll => [new([Key(RideAction.Dodge, "key/dodge")], false, text("own-dragon/roll-dodge"))],
            _ => [],
        };
        return
        [
            new([new(text("key/look"), false)], false, text("own-dragon/steer")), new([sprint, forward], true, text("own-dragon/fast")), new([jump], false, text("own-dragon/up")), fire,
            new([back], false, text("own-dragon/brake")), new([sprint, back], true, text("own-dragon/still")), .. rollRow, new([sneak, jump], true, text("own-dragon/off")),
        ];

        OwnKey Key(RideAction action, string words) => named(action) is { } key ? new(key, true) : new(text(words), false);
    }

    /// <summary>The move entries shown beside her breath bar for whatever is possible in her current state.</summary>
    internal static IReadOnlyList<MountSlot> Slots(OwnMoves moves)
    {
        if (moves == OwnMoves.None) return [];
        List<MountSlot> all = [];
        if (moves.HasFlag(OwnMoves.Bite)) all.Add(new(0, "own-dragon/bite", "key/attack"));
        if (moves.HasFlag(OwnMoves.Swipe)) all.Add(new(1, "own-dragon/swipe"));
        if (moves.HasFlag(OwnMoves.Slam)) all.Add(new(2, "own-dragon/slam"));
        if (moves.HasFlag(OwnMoves.Tail)) all.Add(new(3, "own-dragon/tail"));
        if (moves.HasFlag(OwnMoves.Gust)) all.Add(new(4, "own-dragon/gust"));
        return all;
    }

    internal void Breath(IWildPen pen, OwnDragonModel m, bool showNeeds = false)
    {
        pen.Alpha = m.Alpha;
        pen.Torn(new(0, 0, BreathWidth, BreathHeight));
        pen.Say(text("own-dragon/name"), 34, 9, 18, true, Ink);
        // In words too: red alone doesn't tell everybody.
        if (m.Now.Spent)
        {
            var spent = text("hud/spent");
            pen.Say(spent, BreathWidth - 34 - pen.WidthOf(spent, 16, false), 11, 16, false, Empty);
        }
        var bar = new Box(34, 39, BreathWidth - 68, 12);
        pen.Fill(bar, Groove);
        const int steps = 32;
        var full = bar.Width * (float)Math.Clamp(m.Breath.Fill, 0, 1);
        for (var i = 0; i < steps && full > 0.5f; i++)
        {
            var share = (i + 0.5) / steps;
            var ink = m.Now.Spent ? Empty : HorseHudColors.Mix(HorseHudColors.Mix(From, To, share), HorseHudColors.Mix(FireFrom, FireTo, share), m.Glow);
            pen.Fill(new(bar.X + full * i / steps, bar.Y, full / steps + 0.5f, bar.Height), ink);
        }
        if (showNeeds && m.Now.NeedFlags != 0) DrawNeedBadges(pen, m.Now.NeedFlags, m.Alpha, m.Clock);
    }

    private static void DrawNeedBadges(IWildPen pen, byte flags, double alpha, double clock)
    {
        const float size = 24, gap = 5;
        var x = BreathWidth + 6;
        var y = (BreathHeight - size) / 2;
        ReadOnlySpan<(CareNeedKind Kind, byte Warn, byte Pulse)> list =
        [
            (CareNeedKind.Food, HorseHudMessage.WarnFood, HorseHudMessage.PulseFood),
            (CareNeedKind.Water, HorseHudMessage.WarnWater, HorseHudMessage.PulseWater),
            (CareNeedKind.Rest, HorseHudMessage.WarnRest, HorseHudMessage.PulseRest),
        ];
        foreach (var (kind, warn, pulse) in list)
        {
            if ((flags & warn) == 0) continue;
            var pulsing = (flags & pulse) != 0;
            pen.Alpha = alpha * HorseHudPainter.PulseAlpha(pulsing, clock);
            var tint = HorseHudPainter.NeedColor(kind, pulsing);
            pen.Fill(new(x, y, size, size), Groove, 4);
            pen.Picture(StablePainter.IconOf(kind, small: false), new(x + 3, y + 3, size - 6, size - 6), tint);
            x += size + gap;
        }
        pen.Alpha = alpha;
    }

    internal const float LandingHeight = 34;

    /// <summary>One line over her breath, or over the keys while those are there: which key lands her; and on her way down that she lands, and which key takes it back.</summary>
    internal void Landing(IWildPen pen, OwnDragonModel m, Func<RideAction, string?> named)
    {
        const float size = 17, gap = 9, edge = 22, cap = 26;
        if (m.Lands == OwnLanding.Looks)
        {
            var looks = text("own-dragon/looks");
            var all = pen.WidthOf(looks, size, false);
            Box line = new((BreathWidth - all) / 2 - edge, -LandingHeight - 6 - (KeysHeight + KeysOver) * (float)Wings.Smooth(m.Keys), all + 2 * edge, LandingHeight);
            pen.Alpha = m.Landing * m.Alpha;
            pen.Torn(line);
            pen.Say(looks, line.X + edge, line.Y + 7, size, false, Ink);
            return;
        }
        var dives = m.Lands == OwnLanding.Dives;
        var goes = m.Lands == OwnLanding.Lands || dives;
        var theirs = named(goes ? RideAction.Jump : RideAction.Sneak);
        var (key, says, does) = (theirs ?? text(goes ? "key/jump" : "key/sneak-only"), dives ? text("own-dragon/diving") : goes ? text("own-dragon/landing") : "", dives ? text("own-dragon/pull-out") : text(goes ? "own-dragon/fly-on" : "own-dragon/land"));
        float first = goes ? pen.WidthOf(says, size, false) + 2 * gap : 0, second = (theirs is null ? pen.WidthOf(key, size, true) : KeyCap.WidthOf(pen, key, cap)) + gap, wide = first + second + pen.WidthOf(does, size, false);
        // Nothing on the screen jumps while the keys go.
        var y = -LandingHeight - 6 - (KeysHeight + KeysOver) * (float)Wings.Smooth(m.Keys);
        var x = (BreathWidth - wide) / 2;
        pen.Alpha = m.Landing * m.Alpha;
        pen.Torn(new(x - edge, y, wide + 2 * edge, LandingHeight));
        if (goes) pen.Say(says, x, y + 7, size, false, Ink);
        if (theirs is null) pen.Say(key, x + first, y + 7, size, true, To);
        else KeyCap.Draw(pen, key, x + first + (second - gap) / 2, y + LandingHeight / 2, cap, To, Ink);
        pen.Say(does, x + first + second, y + 7, size, false, Ink);
    }

    /// <summary>From the top of her breath to the bottom of the keys.</summary>
    internal const float KeysOver = OwnDragonPanel.KeysFromBottom - OwnDragonPanel.BreathFromBottom - BreathHeight;

    /// <summary>The mark is so many units wide and high.</summary>
    internal const float MarkSize = 64;

    /// <summary>What their eyes know from the game's own bow: a dot and four strokes. They close round a creature and open before a wall, and where the fire doesn't get they are pale.</summary>
    /// <param name="x">The middle of the picture, and <paramref name="y"/>.</param>
    internal void Mark(IWildPen pen, OwnDragonModel m, float x, float y)
    {
        const float dot = 4, wide = 3, edge = 1.5f;
        var (creature, wall, pale) = ((float)m.Creature, (float)m.Wall, (float)m.Short);
        var (gap, tall) = (11 - 3.5f * creature + 5 * wall, 9 + 3 * creature);
        var ink = HorseHudColors.Mix(HorseHudColors.Mix(Ink, FireTo, wall), Empty, creature);
        void Stroke(float left, float top, float w, float h, Color color) => pen.Fill(new(x + left, y + top, w, h), color, Math.Min(w, h) / 2);
        void All(float grows, Color color)
        {
            Stroke(-dot / 2 - grows, -dot / 2 - grows, dot + 2 * grows, dot + 2 * grows, color);
            Stroke(-wide / 2 - grows, -gap - tall - grows, wide + 2 * grows, tall + 2 * grows, color);
            Stroke(-wide / 2 - grows, gap - grows, wide + 2 * grows, tall + 2 * grows, color);
            Stroke(-gap - tall - grows, -wide / 2 - grows, tall + 2 * grows, wide + 2 * grows, color);
            Stroke(gap - grows, -wide / 2 - grows, tall + 2 * grows, wide + 2 * grows, color);
        }
        // Snow and smoke are as bright as it is.
        pen.Alpha = m.Mark * (1 - 0.55 * pale) * 0.6;
        All(edge, Groove);
        pen.Alpha = m.Mark * (1 - 0.55 * pale);
        All(0, ink);
    }

    /// <summary>The bar under the mark is so wide and high, and so far below the middle.</summary>
    internal const float ChargeWidth = 96, ChargeHeight = 6, ChargeBelow = 40;

    /// <summary>
    /// How much of her fire they hold back: a bar with a notch in it, pale until that is reached, for before it nothing lights it; and with an edge of light once it is full. In their first flights
    /// the key that lights it stands below it as soon as it would.
    /// </summary>
    /// <param name="x">The middle of the picture, and <paramref name="y"/>.</param>
    internal void Charge(IWildPen pen, OwnDragonModel m, float x, float y)
    {
        const float edge = 1.5f, size = 17;
        const int steps = 16;
        var bar = new Box(x - ChargeWidth / 2, y + ChargeBelow, ChargeWidth, ChargeHeight);
        var (ready, whole) = ((float)m.Ready, (float)m.Full);
        pen.Alpha = m.Charge;
        pen.Fill(new(bar.X - edge, bar.Y - edge, bar.Width + 2 * edge, bar.Height + 2 * edge), HorseHudColors.Mix(Groove, Ink, whole), 2);
        pen.Fill(bar, Groove);
        var full = bar.Width * (float)m.Held;
        for (var i = 0; i < steps && full > 0.5f; i++)
        {
            var share = (i + 0.5) / steps * m.Held;
            pen.Fill(new(bar.X + full * i / steps, bar.Y, full / steps + 0.5f, bar.Height), HorseHudColors.Mix(HorseHudColors.Mix(Pale, HorseHudColors.Mix(FireFrom, FireTo, share), ready), Ink, 0.5 * whole));
        }
        pen.Fill(new(bar.X + bar.Width * (float)(DragonCharge.Ready / DragonCharge.Full) - 1, bar.Y - 3, 2, bar.Height + 6), Ink, 1);
        if (!m.Learns) return;
        pen.Alpha = m.Charge * m.Ready;
        var says = string.Format(System.Globalization.CultureInfo.CurrentCulture, text("own-dragon/both"), text("key/attack"));
        var wide = pen.WidthOf(says, size, false);
        pen.Torn(new(x - wide / 2 - 18, bar.Y + 18, wide + 36, 32));
        pen.Say(says, x - wide / 2, bar.Y + 24, size, false, Ink);
    }

    private OwnDragonShows _shows = OwnDragonShows.Flies;

    /// <summary>Two rows in the air, one on the ground.</summary>
    internal void Keys(IWildPen pen, OwnDragonModel m, Func<RideAction, string?> named, BarrelRoll roll = BarrelRoll.Both)
    {
        pen.Alpha = m.Keys;
        const float wide = (KeysWidth - 68) / InARow;
        // The last word is gone while they fade: then they are those it had.
        if (m.Now.Shows) _shows = m.Now.Phase;
        var rows = Rows(named, _shows, (m.Now.Moves & OwnMoves.Bite) != 0, roll);
        pen.Torn(new(0, 0, KeysWidth, KeysHeight - (1 - (rows.Count - 1) / InARow) * KeysRow));
        for (var i = 0; i < rows.Count; i++) Row(pen, rows[i], 34 + i % InARow * wide, 12 + i / InARow * KeysRow, wide - 14);
    }

    private static void Row(IWildPen pen, OwnKeys row, float x, float y, float room)
    {
        const float cap = 28, size = 17, plus = 18, gap = 5;
        var between = (row.Keys.Count - 1) * (row.Together ? plus : gap);
        // A long name in a long language gets smaller, never into its neighbour.
        var fits = Math.Min(1, (room - between) / Math.Max(1, row.Keys.Sum(Wide)));
        var at = x;
        for (var i = 0; i < row.Keys.Count; i++)
        {
            if (i > 0)
            {
                if (row.Together) pen.Say("+", at + (plus - pen.WidthOf("+", size, true)) / 2, y + 4, size, true, Ink);
                at += row.Together ? plus : gap;
            }
            var (key, wide) = (row.Keys[i], Wide(row.Keys[i]) * fits);
            if (key.Known) KeyCap.Draw(pen, key.Says, at + wide / 2, y + cap / 2, cap, To, Ink, wide);
            else pen.Say(key.Says, at, y + 4 + size * (1 - fits) / 2, size * fits, true, To);
            at += wide;
        }
        pen.Say(row.Does, x, y + cap + 2, size * Math.Min(1, room / Math.Max(1, pen.WidthOf(row.Does, size, false))), false, Ink);

        float Wide(OwnKey key) => key.Known ? KeyCap.WidthOf(pen, key.Says, cap) : pen.WidthOf(key.Says, size, true);
    }
}
